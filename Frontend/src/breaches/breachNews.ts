import { ApiError, type ApiClient } from '../api/client';
import type { ClientRequests, RecordCommand } from '../api/clientRequests';
import {
  breachPlantingRelation,
  mediaContentRelation,
  type SirenAction,
  type SirenEntity,
} from '../api/siren';
import { readContentBlocks, type ContentBlock } from '../content/contentBlocks';
import { linkHref } from '../device/deviceApi';
import { findAction } from '../networks/characterSession';

/** An active story of the breached network, as its list names it (WEBFORM-14). */
export interface BreachHeadline {
  readonly storyId: string;
  readonly title: string;
  /** `null` when the story's author no longer exists. */
  readonly displayAuthor: string | null;
  readonly startsAtUtc: string;
  readonly version: number;
  /** A character proved the story fake (SPEC-71). */
  readonly isFlaggedAsFake: boolean;
}

export interface BreachNews {
  /** Newest start first. */
  readonly headlines: readonly BreachHeadline[];
  /** Seconds, counted by the server, until a story starts or ends; `null` when none is coming. */
  readonly nextChangeInSeconds: number | null;
  /** Where a story can be planted; `null` when this hacker may not plant one (SPEC-56). */
  readonly plantingHref: string | null;
}

/** What the hacker can do with a story they have opened with a challenge. */
export interface BreachStoryEditing {
  /** The body as typed. */
  readonly body: string;
  readonly change: SirenAction;
  readonly preview: SirenAction;
  readonly close: SirenAction;
}

export interface BreachStory extends BreachHeadline {
  /** The level of its lock, only while the game shows levels to hackers (SPEC-26). */
  readonly level: number | null;
  readonly bodyBlocks: readonly ContentBlock[];
  /** Where a picture or video is loaded, with `{mediaId}` to fill in. */
  readonly mediaContent: string | null;
  /** `null` while changing it takes a challenge first. */
  readonly editing: BreachStoryEditing | null;
}

export interface StoryDraft {
  readonly title: string;
  readonly body: string;
}

/** The version a draft was written on, as far as this client knows what the server holds. */
export interface StoryVersion {
  readonly storyId: string;
  readonly version: number;
}

export async function loadBreachNews(client: ApiClient, href: string): Promise<BreachNews> {
  const entity = await client.getResource(href);
  const { nextChangeInSeconds } = entity.properties ?? {};
  return {
    headlines: (entity.entities ?? []).map(readHeadline),
    nextChangeInSeconds: typeof nextChangeInSeconds === 'number' ? nextChangeInSeconds : null,
    plantingHref: linkHref(entity, breachPlantingRelation),
  };
}

export async function loadBreachStory(client: ApiClient, href: string): Promise<BreachStory> {
  const entity = await client.getResource(href);
  const { level, bodyBlocks } = entity.properties ?? {};
  return {
    ...readHeadline(entity),
    level: typeof level === 'number' ? level : null,
    bodyBlocks: readContentBlocks(bodyBlocks),
    mediaContent: linkHref(entity, mediaContentRelation),
    editing: readEditing(entity),
  };
}

export async function previewStoryBody(
  client: ApiClient,
  action: SirenAction,
  body: string,
): Promise<readonly ContentBlock[]> {
  const entity = await client.submitAction(action, { body }, { mayGiveUp: true });
  return readContentBlocks(entity?.properties?.blocks);
}

/** Closes an unanswered change; returns what it had done, or `null` when it did nothing. */
export async function closeStoryRequest(
  client: ApiClient,
  action: SirenAction,
  _kind: string,
  requestId: string,
): Promise<SirenEntity | null> {
  const entity = await client.submitAction(action, { requestId }, { mayGiveUp: true });
  if (entity === null || typeof entity.properties?.succeeded !== 'boolean') {
    throw unreadable();
  }
  return entity.properties.succeeded ? entity : null;
}

/**
 * Saves the hacker's text. When an earlier change's answer was lost, it first learns what that one did, so the hacker's
 * own change never makes this one stale.
 * @param onSettled Receives what the server holds now, to be used when saving has to be tried again.
 */
export async function changeStory(
  requests: ClientRequests,
  target: StoryVersion,
  action: SirenAction,
  draft: StoryDraft,
  onSettled: (target: StoryVersion) => void,
): Promise<StoryVersion> {
  const command = ({ storyId, version }: StoryVersion): RecordCommand => ({
    kind: 'changeStory',
    subject: storyId,
    action,
    values: { version, title: draft.title, body: draft.body },
  });
  const earlier = await requests.settle(command(target));
  const current = earlier === null ? target : readVersion(earlier.result);
  onSettled(current);
  return readVersion(await requests.send(command(current)));
}

function readHeadline(entity: SirenEntity): BreachHeadline {
  const { title, displayAuthor, startsAtUtc, isFlaggedAsFake } = entity.properties ?? {};
  if (typeof title !== 'string' || typeof startsAtUtc !== 'string') {
    throw unreadable();
  }
  return {
    ...readVersion(entity),
    title,
    displayAuthor: typeof displayAuthor === 'string' ? displayAuthor : null,
    startsAtUtc,
    isFlaggedAsFake: isFlaggedAsFake === true,
  };
}

export function readVersion(entity: SirenEntity): StoryVersion {
  const { storyId, version } = entity.properties ?? {};
  if (typeof storyId !== 'string' || typeof version !== 'number') {
    throw unreadable();
  }
  return { storyId, version };
}

function readEditing(entity: SirenEntity): BreachStoryEditing | null {
  const body = entity.properties?.body;
  const change = findAction(entity, 'change-story');
  const preview = findAction(entity, 'preview-body');
  const close = findAction(entity, 'close-request');
  return typeof body !== 'string' || change === null || preview === null || close === null
    ? null
    : { body, change, preview, close };
}

function unreadable(): ApiError {
  return new ApiError(500, 'errors.requestFailed');
}
