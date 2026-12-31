import { ApiError, type ApiClient } from '../api/client';
import type { ClientRequests, RecordCommand } from '../api/clientRequests';
import type { SirenAction, SirenEntity } from '../api/siren';
import { findAction } from '../networks/characterSession';
import { loadBreachNews, readVersion, type StoryVersion } from './breachNews';

/** What the server calls the news service of a network when a story is planted there (CROSSCUT-03). */
export const plantingTargetKind = 'plantedStory';

/** What a hacker who has won the challenge can do. */
export interface PlantingActions {
  readonly plant: SirenAction;
  readonly preview: SirenAction;
  readonly close: SirenAction;
}

/** Planting a story in the news of the breached network (SPEC-56). */
export interface BreachPlanting {
  /** What the challenge is on. */
  readonly targetId: string;
  /** The level of its lock, only while the game shows levels to hackers (SPEC-26). */
  readonly level: number | null;
  readonly maximumTitleLength: number;
  readonly maximumBylineLength: number;
  /** `null` while planting takes a challenge first. */
  readonly actions: PlantingActions | null;
}

export interface PlantedStoryDraft {
  readonly title: string;
  readonly byline: string;
  readonly body: string;
}

/** @throws ApiError when the news no longer offers planting to this hacker. */
export async function loadPlanting(client: ApiClient, newsHref: string): Promise<BreachPlanting> {
  const { plantingHref } = await loadBreachNews(client, newsHref);
  if (plantingHref === null) {
    throw new ApiError(403, 'errors.plantingNotAllowed');
  }
  const entity = await client.getResource(plantingHref);
  const { targetId, level, maximumTitleLength, maximumBylineLength } = entity.properties ?? {};
  if (
    typeof targetId !== 'string' ||
    typeof maximumTitleLength !== 'number' ||
    typeof maximumBylineLength !== 'number'
  ) {
    throw new ApiError(500, 'errors.requestFailed');
  }
  return {
    targetId,
    level: typeof level === 'number' ? level : null,
    maximumTitleLength,
    maximumBylineLength,
    actions: readActions(entity),
  };
}

/**
 * Plants the hacker's story. A won challenge is good for one story, so when an earlier try whose answer was lost had
 * planted one, that one stays and nothing more is sent.
 */
export async function plantStory(
  requests: ClientRequests,
  action: SirenAction,
  { title, byline, body }: PlantedStoryDraft,
): Promise<StoryVersion> {
  const command: RecordCommand = {
    kind: 'plantStory',
    subject: 'planting',
    action,
    values: { title, byline, body },
  };
  const earlier = await requests.settle(command);
  return readVersion(earlier === null ? await requests.send(command) : earlier.result);
}

function readActions(entity: SirenEntity): PlantingActions | null {
  const plant = findAction(entity, 'plant-story');
  const preview = findAction(entity, 'preview-body');
  const close = findAction(entity, 'close-request');
  return plant === null || preview === null || close === null ? null : { plant, preview, close };
}
