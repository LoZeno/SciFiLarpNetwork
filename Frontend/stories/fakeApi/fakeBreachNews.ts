import {
  breachNewsRelation,
  breachPlantingRelation,
  breachRelation,
  mediaContentRelation,
} from '../../src/api/siren';
import { fakeBody } from './fakeStorage';
import { breachPath, errorResponse, sirenResponse } from './sirenResources';

export const breachNewsPath = `${breachPath}/news`;

const plantingPath = `${breachNewsPath}/planting`;
const mediaContentPath = '/api/v1/device/media/{mediaId}/content';

export interface FakeBreachStory {
  readonly storyId: string;
  readonly title: string;
  readonly body: string;
  /** Absent when the author no longer exists. */
  readonly displayAuthor?: string;
  readonly startsAtUtc?: string;
  /** What changing it needs. */
  readonly level: number;
  /** The hacker has opened it before the page was loaded. */
  readonly isOpen?: boolean;
  readonly isFlaggedAsFake?: boolean;
  /** When it leaves the news, counted from the start of the fake server. */
  readonly endsInSeconds?: number;
}

/** Planting a story there (SPEC-56). */
export interface FakePlanting {
  /** The network, which is what the challenge is on. */
  readonly networkId: string;
  readonly level: number;
  /** The hacker has won the challenge before the page was loaded. */
  readonly isOpen?: boolean;
}

interface StoredStory extends FakeBreachStory {
  readonly version: number;
}

interface ChangeBody {
  readonly requestId: string;
  readonly version: number;
  readonly title: string;
  readonly body: string;
}

interface PlantBody {
  readonly requestId: string;
  readonly title: string;
  readonly byline: string;
  readonly body: string;
}

/** The active stories of the fake breached network, newest start first (WEBFORM-14). */
export class FakeBreachNews {
  private stories: readonly StoredStory[];
  private readonly startedAt: number;
  private readonly openIds: Set<string>;
  /** The version each request id saved. */
  private readonly saved = new Map<
    string,
    { readonly storyId: string; readonly version: number }
  >();

  private mayPlant: boolean;

  constructor(
    stories: readonly FakeBreachStory[],
    private readonly showsLevels: boolean,
    private readonly now: () => number,
    /** Absent when the hacker's level is too low. */
    private readonly planting?: FakePlanting,
  ) {
    this.mayPlant = planting?.isOpen === true;
    this.startedAt = now();
    this.stories = stories.map((story) => ({ ...story, version: 1 }));
    this.openIds = new Set(
      stories.filter(({ isOpen }) => isOpen === true).map(({ storyId }) => storyId),
    );
  }

  /** A challenge on a story, or on the news service of the network, was won. */
  hack(targetId: string): void {
    this.openIds.add(targetId);
    this.mayPlant ||= targetId === this.planting?.networkId;
  }

  /** A game master raises its difficulty above what the hacker has beaten. */
  lock(storyId: string): void {
    this.openIds.delete(storyId);
  }

  /** A game master, or another hacker, saves the story. */
  edit(storyId: string, values: Partial<FakeBreachStory>): void {
    this.stories = this.stories.map((story) =>
      story.storyId === storyId ? { ...story, ...values, version: story.version + 1 } : story,
    );
  }

  /** A character proves the story fake, or a game master removes the flag. The version stays. */
  flag(storyId: string, isFlaggedAsFake = true): void {
    this.stories = this.stories.map((story) =>
      story.storyId === storyId ? { ...story, isFlaggedAsFake } : story,
    );
  }

  /** @param route What follows the address of the news, such as `/fleet/changes`. */
  answer(method: string, route: string, body: unknown): Response {
    if (route === '') {
      return sirenResponse(this.list());
    }
    if (route === '/closed-requests') {
      return this.close(body as ChangeBody);
    }
    if (route.startsWith('/planting')) {
      return this.answerPlanting(route.slice('/planting'.length), body);
    }
    const [, storyId = '', command = ''] = /^\/([^/]+)(?:\/(.+))?$/.exec(route) ?? [];
    const story = this.active().find((active) => active.storyId === decodeURIComponent(storyId));
    if (story === undefined) {
      return errorResponse(404, 'errors.breachStoryGone');
    }
    if (method === 'GET') {
      return sirenResponse(this.details(story));
    }
    if (!this.openIds.has(story.storyId)) {
      return errorResponse(403, 'errors.breachStoryLocked');
    }
    return command === 'changes'
      ? this.change(story, body as ChangeBody)
      : sirenResponse({
          class: ['content-preview'],
          properties: { blocks: fakeBody((body as ChangeBody).body) },
        });
  }

  private close({ requestId }: { readonly requestId: string }): Response {
    const known = this.saved.get(requestId);
    return sirenResponse({
      class: ['closed-request'],
      properties: { succeeded: known !== undefined, ...known },
    });
  }

  private answerPlanting(command: string, body: unknown): Response {
    if (this.planting === undefined) {
      return errorResponse(403, 'errors.plantingNotAllowed');
    }
    switch (command) {
      case '':
        return sirenResponse(this.plantingEntity(this.planting));
      case '/closed-requests':
        return this.close(body as PlantBody);
      case '/body-preview':
        return sirenResponse({
          class: ['content-preview'],
          properties: { blocks: fakeBody((body as PlantBody).body) },
        });
      default:
        return this.plant(body as PlantBody);
    }
  }

  /** One won challenge plants one story, and the same request id plants once. */
  private plant({ requestId, title, byline, body }: PlantBody): Response {
    if (!this.saved.has(requestId)) {
      if (!this.mayPlant) {
        return errorResponse(403, 'errors.plantingLocked');
      }
      if (title.trim() === '') {
        return errorResponse(400, 'errors.invalidNewsTitle');
      }
      if (byline.trim() === '') {
        return errorResponse(400, 'errors.invalidByline');
      }
      const storyId = `planted-${this.saved.size + 1}`;
      this.stories = [
        { storyId, title, body, displayAuthor: byline, level: 1, version: 1 },
        ...this.stories,
      ];
      this.mayPlant = false;
      this.saved.set(requestId, { storyId, version: 1 });
    }
    return sirenResponse({
      class: ['saved-breach-story'],
      properties: { ...this.saved.get(requestId) },
      links: [{ rel: ['self'], href: hrefOf(this.saved.get(requestId)!.storyId) }],
    });
  }

  private plantingEntity({ networkId, level }: FakePlanting) {
    return {
      class: ['breach-planting'],
      properties: {
        targetId: networkId,
        isLocked: !this.mayPlant,
        ...(!this.mayPlant && this.showsLevels ? { level } : {}),
        maximumTitleLength: 200,
        maximumBodyLength: 20_000,
        maximumBylineLength: 64,
      },
      links: [
        { rel: ['self'], href: plantingPath },
        { rel: [breachNewsRelation], href: breachNewsPath },
      ],
      ...(this.mayPlant
        ? {
            actions: [
              post('plant-story', `${plantingPath}/stories`),
              post('preview-body', `${plantingPath}/body-preview`),
              post('close-request', `${plantingPath}/closed-requests`),
            ],
          }
        : {}),
    };
  }

  private change(
    { storyId, version: current }: StoredStory,
    { requestId, version, title, body }: ChangeBody,
  ): Response {
    if (!this.saved.has(requestId)) {
      if (version !== current) {
        return errorResponse(409, 'errors.changedOnAnotherDevice');
      }
      if (title.trim() === '') {
        return errorResponse(400, 'errors.invalidNewsTitle');
      }
      this.edit(storyId, { title, body });
      this.saved.set(requestId, { storyId, version: current + 1 });
    }
    return sirenResponse({
      class: ['saved-breach-story'],
      properties: { ...this.saved.get(requestId) },
      links: [{ rel: ['self'], href: hrefOf(storyId) }],
    });
  }

  private active(): readonly StoredStory[] {
    return this.stories.filter((story) => this.secondsLeft(story) > 0);
  }

  private secondsLeft({ endsInSeconds = Infinity }: StoredStory): number {
    return endsInSeconds - (this.now() - this.startedAt) / 1000;
  }

  private list() {
    const active = this.active();
    const next = Math.min(...active.map((story) => this.secondsLeft(story)));
    return {
      class: ['breach-news', 'collection'],
      properties: Number.isFinite(next) ? { nextChangeInSeconds: Math.ceil(next) } : {},
      entities: active.map((story) => ({
        rel: ['item'],
        class: ['breach-story'],
        href: hrefOf(story.storyId),
        properties: headlineOf(story),
      })),
      links: [
        { rel: ['self'], href: breachNewsPath },
        { rel: [breachRelation], href: breachPath },
        ...(this.planting === undefined
          ? []
          : [{ rel: [breachPlantingRelation], href: plantingPath }]),
      ],
    };
  }

  private details(story: StoredStory) {
    const isLocked = !this.openIds.has(story.storyId);
    const href = hrefOf(story.storyId);
    return {
      class: ['breach-story'],
      properties: {
        ...headlineOf(story),
        isLocked,
        bodyBlocks: fakeBody(story.body),
        ...(isLocked ? {} : { body: story.body }),
        ...(isLocked && this.showsLevels ? { level: story.level } : {}),
      },
      links: [
        { rel: ['self'], href },
        { rel: [breachNewsRelation], href: breachNewsPath },
        { rel: [breachRelation], href: breachPath },
        { rel: [mediaContentRelation], href: mediaContentPath },
      ],
      ...(isLocked
        ? {}
        : {
            actions: [
              post('change-story', `${href}/changes`),
              post('preview-body', `${href}/body-preview`),
              post('close-request', `${breachNewsPath}/closed-requests`),
            ],
          }),
    };
  }
}

function headlineOf({
  storyId,
  title,
  displayAuthor,
  startsAtUtc,
  version,
  isFlaggedAsFake = false,
}: StoredStory) {
  return {
    storyId,
    title,
    ...(displayAuthor === undefined ? {} : { displayAuthor }),
    startsAtUtc: startsAtUtc ?? '2027-05-01T10:00:00Z',
    version,
    isFlaggedAsFake,
  };
}

function hrefOf(storyId: string): string {
  return `${breachNewsPath}/${encodeURIComponent(storyId)}`;
}

function post(name: string, href: string) {
  return { name, href, method: 'POST', type: 'application/json', title: name };
}
