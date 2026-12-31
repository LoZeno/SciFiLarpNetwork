import { ApiError, type ApiClient } from '../api/client';
import { mediaContentRelation, type SirenAction, type SirenEntity } from '../api/siren';
import { readContentBlocks, type ContentBlock } from '../content/contentBlocks';
import { linkHref } from '../device/deviceApi';
import { findAction } from '../networks/characterSession';

/** How long the feed, or an open story, waits before it tries again what failed. */
export const retryAfterFailureSeconds = 30;

export const notFoundCode = 'errors.notFound';

export interface Headline {
  readonly storyId: string;
  readonly title: string;
  /** `null` when the story's author no longer exists. */
  readonly displayAuthor: string | null;
  readonly startsAtUtc: string;
  readonly isRead: boolean;
  /** It does not change when the story is flagged as fake. */
  readonly version: number;
  /** A character proved the story fake (SPEC-71). */
  readonly isFlaggedAsFake: boolean;
}

/** What gives a story its place in the server's order. */
type StoryPlace = Pick<Headline, 'storyId' | 'startsAtUtc'>;

/** The stories active now on the signed-in network, in the server's order: newest start first (WEBFORM-36). */
export interface NewsFeed {
  readonly headlines: readonly Headline[];
  readonly unreadCount: number;
  /** Seconds, counted by the server, until a story starts or ends; `null` when none is coming. */
  readonly nextChangeInSeconds: number | null;
}

export interface NewsStory extends Headline {
  readonly bodyBlocks: readonly ContentBlock[];
  /** Where a picture or video is loaded, with `{mediaId}` to fill in. */
  readonly mediaContent: string | null;
  readonly markRead: SirenAction;
  /** Checks whether the story is fake; `null` when the character cannot, or when it is flagged already. */
  readonly flagAsFake: SirenAction | null;
}

export async function loadNewsFeed(client: ApiClient, href: string): Promise<NewsFeed> {
  const entity = await client.getResource(href);
  const { unreadCount, nextChangeInSeconds } = entity.properties ?? {};
  if (typeof unreadCount !== 'number') {
    throw unreadable();
  }
  return {
    headlines: (entity.entities ?? []).map(readHeadline).filter((headline) => headline !== null),
    unreadCount,
    nextChangeInSeconds: typeof nextChangeInSeconds === 'number' ? nextChangeInSeconds : null,
  };
}

/** The address of a story, which the page's own address names, so it can be asked for after it left the feed. */
export function storyHref(feedHref: string, storyId: string): string {
  return `${feedHref}/${encodeURIComponent(storyId)}`;
}

export async function loadNewsStory(client: ApiClient, href: string): Promise<NewsStory> {
  const entity = await client.getResource(href);
  const headline = readHeadline(entity);
  const markRead = findAction(entity, 'mark-read');
  if (headline === null || markRead === null) {
    throw unreadable();
  }
  return {
    ...headline,
    bodyBlocks: readContentBlocks(entity.properties?.['bodyBlocks']),
    mediaContent: linkHref(entity, mediaContentRelation),
    markRead,
    flagAsFake: findAction(entity, 'flag-as-fake'),
  };
}

/** @returns Whether the story is proved fake, and so flagged for every reader. A check can be repeated. */
export async function checkStory(client: ApiClient, action: SirenAction): Promise<boolean> {
  const entity = await client.submitAction(action, {}, { mayGiveUp: true });
  const isProvenFake = entity?.properties?.isProvenFake;
  if (typeof isProvenFake !== 'boolean') {
    throw unreadable();
  }
  return isProvenFake;
}

/** Marks the version the player was shown read, so an edit they have not seen stays unread. */
export async function markStoryRead(client: ApiClient, story: NewsStory): Promise<void> {
  await client.submitAction(story.markRead, { version: story.version }, { mayGiveUp: true });
}

/** The stories next to one in the feed, also when that one has left it: its place follows from its start. */
export function neighboursOf<Listed extends StoryPlace>(
  headlines: readonly Listed[],
  story: StoryPlace,
): { readonly newer: Listed | null; readonly older: Listed | null } {
  const index = headlines.findIndex(({ storyId }) => storyId === story.storyId);
  if (index >= 0) {
    return { newer: headlines[index - 1] ?? null, older: headlines[index + 1] ?? null };
  }
  const following = headlines.findIndex((headline) => comesAfter(headline, story));
  const place = following < 0 ? headlines.length : following;
  return { newer: headlines[place - 1] ?? null, older: headlines[place] ?? null };
}

/** The server's order: newest start first, and the highest id first among stories that start together. */
function comesAfter(headline: StoryPlace, story: StoryPlace): boolean {
  const difference = Date.parse(headline.startsAtUtc) - Date.parse(story.startsAtUtc);
  return difference < 0 || (difference === 0 && headline.storyId < story.storyId);
}

function readHeadline(entity: SirenEntity): Headline | null {
  const { storyId, title, displayAuthor, startsAtUtc, isRead, version, isFlaggedAsFake } =
    entity.properties ?? {};
  return typeof storyId === 'string' &&
    typeof title === 'string' &&
    typeof startsAtUtc === 'string' &&
    typeof version === 'number'
    ? {
        storyId,
        title,
        displayAuthor: typeof displayAuthor === 'string' ? displayAuthor : null,
        startsAtUtc,
        isRead: isRead === true,
        version,
        isFlaggedAsFake: isFlaggedAsFake === true,
      }
    : null;
}

function unreadable(): ApiError {
  return new ApiError(500, 'errors.requestFailed');
}
