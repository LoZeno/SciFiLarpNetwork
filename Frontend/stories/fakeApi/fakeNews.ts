import {
  characterSessionRelation,
  liveUpdatesRelation,
  mediaContentRelation,
  newsFeedRelation,
} from '../../src/api/siren';
import { fakeBlocks, type Interruption } from './fakeContacts';
import { errorResponse, livePath, sessionPath, sirenResponse } from './sirenResources';

export const newsPath = '/api/v1/device/news';

/** Offered on the session of every character. */
export const newsFeature = { relation: newsFeedRelation, title: 'News', href: newsPath };

export interface FakeNewsStory {
  readonly storyId: string;
  readonly title: string;
  readonly displayAuthor: string | null;
  readonly body: string;
  /** A picture or video placed below the body, with its text. */
  readonly media?: {
    readonly mediaId: string;
    readonly text: string;
    readonly kind: 'picture' | 'video';
  };
  readonly startsAtUtc: string;
  readonly endsAtUtc: string;
  readonly version: number;
  /** The version the character has read; 0 when none. */
  readonly readVersion: number;
  /** The level of the hacker who planted it; absent for a real story (SPEC-71). */
  readonly plantedAtLevel?: number;
  readonly isFlaggedAsFake?: boolean;
}

/** What the fake server's clock shows when a test or story opens, unless it says otherwise. */
export const newsNow = '2026-06-01T12:00:00Z';

export function newsStory(values: Partial<FakeNewsStory> = {}): FakeNewsStory {
  return {
    storyId: 'story-fleet',
    title: 'Fleet arrives',
    displayAuthor: 'Vex',
    body: 'The fleet arrives **tonight**.',
    startsAtUtc: '2026-06-01T09:30:00Z',
    endsAtUtc: '2027-06-01T09:30:00Z',
    version: 1,
    readVersion: 0,
    ...values,
  };
}

const maximumWaitSeconds = 3600;

/**
 * The server's news of the signed-in network, kept in memory. It has its own clock, which starts at `now` and runs
 * as fast as the device's, so the device's clock can be wrong.
 */
export class FakeNews {
  private readonly interruptions = new Map<string, Interruption[]>();
  private readonly clockDifference: number;

  constructor(
    private stored: readonly FakeNewsStory[] = [],
    now: string = newsNow,
    /** Absent for a character without Access Cybersecurity. */
    private readonly cybersecurityLevel?: number,
  ) {
    this.clockDifference = Date.parse(now) - Date.now();
  }

  get stories(): readonly FakeNewsStory[] {
    return this.stored;
  }

  /** The server's time so many seconds from now. */
  timeIn(seconds: number): string {
    return new Date(this.now() + seconds * 1000).toISOString();
  }

  publish(story: FakeNewsStory): void {
    this.stored = [...this.stored, story];
  }

  /** A game master's edit, which makes the story unread again. */
  edit(storyId: string, values: Partial<FakeNewsStory>): void {
    this.replace(storyId, (story) => ({ ...story, ...values, version: story.version + 1 }));
  }

  /** Another character proves the story fake, or a game master removes the flag. The version stays. */
  flag(storyId: string, isFlaggedAsFake = true): void {
    this.replace(storyId, (story) => ({ ...story, isFlaggedAsFake }));
  }

  end(storyId: string): void {
    this.replace(storyId, (story) => ({ ...story, endsAtUtc: this.timeIn(0) }));
  }

  /** Interrupts the next request with this method and route, such as `GET`, `GET /:id` or `POST /:id/fake-check`. */
  interrupt(request: string, interruption: Interruption): this {
    this.interruptions.set(request, [...(this.interruptions.get(request) ?? []), interruption]);
    return this;
  }

  /** @throws a `TypeError`, as `fetch` does, when the request or its answer is lost. */
  answer(method: string, path: string, body: unknown): Response {
    const [, storyId = '', rest = ''] =
      /^\/([^/]+)(\/read|\/fake-check)?$/.exec(path.slice(newsPath.length)) ?? [];
    const request = `${method} ${storyId === '' ? '' : `/:id${rest}`}`.trim();
    const interruption = this.interruptions.get(request)?.shift();
    if (interruption === 'requestLost') {
      throw new TypeError('Failed to fetch');
    }
    if (typeof interruption === 'object') {
      return errorResponse(interruption.status, interruption.code, interruption.errors);
    }
    const response = this.carryOut(request, storyId, body);
    if (interruption === 'answerLost') {
      throw new TypeError('Failed to fetch');
    }
    return response;
  }

  private carryOut(request: string, storyId: string, body: unknown): Response {
    if (request === 'GET') {
      return sirenResponse(this.feedResource());
    }
    const story = this.active().find((active) => active.storyId === storyId);
    if (story === undefined) {
      return errorResponse(404, 'errors.notFound');
    }
    if (request === 'GET /:id') {
      return sirenResponse(storyResource(story, this.cybersecurityLevel !== undefined));
    }
    if (request === 'POST /:id/fake-check') {
      return this.check(story);
    }
    const { version } = (body ?? {}) as { readonly version?: unknown };
    if (request !== 'POST /:id/read' || typeof version !== 'number') {
      return errorResponse(400, 'errors.validation');
    }
    this.replace(storyId, (read) => ({
      ...read,
      readVersion: Math.max(read.readVersion, Math.min(version, read.version)),
    }));
    return sirenResponse(this.feedResource());
  }

  private check({ storyId, plantedAtLevel = Infinity }: FakeNewsStory): Response {
    if (this.cybersecurityLevel === undefined) {
      return errorResponse(403, 'errors.characterSkillRequired');
    }
    const isProvenFake = this.cybersecurityLevel >= plantedAtLevel;
    if (isProvenFake) {
      this.flag(storyId);
    }
    return sirenResponse({
      class: ['news-story-check'],
      properties: { isProvenFake },
      links: [{ rel: ['up'], href: `${newsPath}/${storyId}` }],
    });
  }

  private replace(storyId: string, change: (story: FakeNewsStory) => FakeNewsStory): void {
    this.stored = this.stored.map((story) => (story.storyId === storyId ? change(story) : story));
  }

  private now(): number {
    return Date.now() + this.clockDifference;
  }

  private active(): readonly FakeNewsStory[] {
    const now = this.now();
    return this.stored
      .filter(
        ({ startsAtUtc, endsAtUtc }) =>
          Date.parse(startsAtUtc) <= now && Date.parse(endsAtUtc) > now,
      )
      .sort(
        (one, other) =>
          Date.parse(other.startsAtUtc) - Date.parse(one.startsAtUtc) ||
          (other.storyId < one.storyId ? -1 : 1),
      );
  }

  private feedResource() {
    const now = this.now();
    const active = this.active();
    const changes = this.stored
      .flatMap(({ startsAtUtc, endsAtUtc }) => [Date.parse(startsAtUtc), Date.parse(endsAtUtc)])
      .filter((time) => time > now);
    return {
      class: ['news-feed', 'collection'],
      properties: {
        unreadCount: active.filter((story) => !isRead(story)).length,
        ...(changes.length === 0
          ? {}
          : {
              nextChangeInSeconds: Math.min(
                maximumWaitSeconds,
                Math.ceil((Math.min(...changes) - now) / 1000),
              ),
            }),
      },
      entities: active.map((story) => ({
        rel: ['item'],
        class: ['news-story'],
        href: `${newsPath}/${story.storyId}`,
        properties: headlineProperties(story),
      })),
      links: [
        { rel: ['self'], href: newsPath },
        { rel: [characterSessionRelation], href: sessionPath },
        { rel: [liveUpdatesRelation], href: livePath },
      ],
    };
  }
}

function isRead(story: FakeNewsStory): boolean {
  return story.readVersion >= story.version;
}

function headlineProperties(story: FakeNewsStory) {
  return {
    storyId: story.storyId,
    title: story.title,
    displayAuthor: story.displayAuthor,
    startsAtUtc: story.startsAtUtc,
    isRead: isRead(story),
    version: story.version,
    isFlaggedAsFake: story.isFlaggedAsFake === true,
  };
}

function storyResource(story: FakeNewsStory, mayCheck: boolean) {
  const href = `${newsPath}/${story.storyId}`;
  return {
    class: ['news-story'],
    properties: {
      ...headlineProperties(story),
      bodyBlocks: [
        ...fakeBlocks(story.body),
        ...(story.media === undefined
          ? []
          : [
              {
                type: 'media',
                indent: 0,
                mediaText: story.media.text,
                mediaId: story.media.mediaId,
                mediaKind: story.media.kind,
              },
            ]),
      ],
    },
    links: [
      { rel: ['self'], href },
      { rel: [newsFeedRelation], href: newsPath },
      { rel: [mediaContentRelation], href: '/api/v1/device/media/{mediaId}/content' },
    ],
    actions: [
      {
        name: 'mark-read',
        title: 'mark-read',
        href: `${href}/read`,
        method: 'POST',
        type: 'application/json',
        fields: [{ name: 'version', type: 'hidden' }],
      },
      ...(mayCheck && story.isFlaggedAsFake !== true
        ? [
            {
              name: 'flag-as-fake',
              title: 'flag-as-fake',
              href: `${href}/fake-check`,
              method: 'POST',
              type: 'application/json',
            },
          ]
        : []),
    ],
  };
}
