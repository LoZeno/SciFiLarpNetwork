import type { ApiClient } from '../api/client';
import type { SirenAction, SirenEntity } from '../api/siren';
import { linkHref } from '../device/deviceApi';
import { unreadable } from '../identification/cardIdentification';
import { findAction } from '../networks/characterSession';

/** What a challenge is played against, as the server names it, such as `datapad` (CROSSCUT-03). */
export interface ChallengeTarget {
  readonly kind: string;
  readonly id: string;
}

/** The refusal of a tracking challenge when there is nothing left to find (SPEC-70). */
export const nothingToTrackCode = 'errors.nothingToTrack';

/** What a panel knows of its target when it has gone; `unknown` when no answer told how the challenge ended. */
export type TargetOutcome = 'opened' | 'notOpened' | 'unknown';

/** The challenge that runs in this session. */
export interface RunningChallenge {
  readonly href: string;
  readonly target: ChallengeTarget;
  readonly secondsLeft: number;
}

export interface Challenges {
  readonly running: RunningChallenge | null;
  readonly start: SirenAction;
  readonly closeStart: SirenAction;
}

/** A challenge as the server last described it. */
export interface HackingChallenge {
  readonly id: string;
  readonly href: string;
  readonly secondsLeft: number;
  readonly requiredHits: number;
  readonly hits: number;
  /** The number of the next key the server takes; every key before it was handled. */
  readonly nextKey: number;
  readonly maxKeystrokesPerSecond: number;
  readonly outcome: 'running' | 'succeeded' | 'failed';
  /** After a failure, the wait before the next try; `null` for none. */
  readonly cooldownSeconds: number | null;
  /** The next two are `null` once the challenge has ended. */
  readonly sendKeys: SirenAction | null;
  readonly giveUp: SirenAction | null;
}

export interface KeyGroup {
  /** The number of the first key; the first key of a challenge is 1. */
  readonly firstKey: number;
  readonly keys: string;
  /** The time is over and the player has no more keys to send. */
  readonly noneLeft: boolean;
}

export async function loadChallenges(client: ApiClient, href: string): Promise<Challenges> {
  const entity = await client.getResource(href);
  const start = findAction(entity, 'start-hacking-challenge');
  const closeStart = findAction(entity, 'close-start');
  if (start === null || closeStart === null) {
    throw unreadable();
  }
  const item = entity.entities?.find((part) => part.class?.includes('hacking-challenge'));
  return { running: item === undefined ? null : readRunning(item), start, closeStart };
}

export async function loadChallenge(client: ApiClient, href: string): Promise<HackingChallenge> {
  return readChallenge(await client.getResource(href));
}

export async function sendKeys(
  client: ApiClient,
  action: SirenAction,
  { firstKey, keys, noneLeft }: KeyGroup,
): Promise<HackingChallenge> {
  return readChallenge(
    await client.submitAction(action, { firstKey, keys, noneLeft }, { mayGiveUp: true }),
  );
}

export async function giveUpChallenge(
  client: ApiClient,
  action: SirenAction,
): Promise<HackingChallenge> {
  return readChallenge(await client.submitAction(action, {}, { mayGiveUp: true }));
}

/** Closes a start whose answer was lost; `null` when it had done nothing, and never will. */
export async function closeStart(
  client: ApiClient,
  action: SirenAction,
  _kind: string,
  requestId: string,
): Promise<SirenEntity | null> {
  const closed = await client.submitAction(action, { requestId }, { mayGiveUp: true });
  if (closed === null) {
    throw unreadable();
  }
  return closed.properties?.succeeded === true ? closed : null;
}

/** The address of the challenge a closed start had started; `null` when it opened its target without one. */
export function startedChallengeHref(closedStart: SirenEntity): string | null {
  return linkHref(closedStart, 'item');
}

export function readChallenge(entity: SirenEntity | null): HackingChallenge {
  if (entity === null) {
    throw unreadable();
  }
  const {
    challengeId,
    secondsLeft,
    requiredHits,
    hits,
    nextKey,
    maxKeystrokesPerSecond,
    outcome,
    cooldownSeconds,
  } = entity.properties ?? {};
  const href = linkHref(entity, 'self');
  if (
    typeof challengeId !== 'string' ||
    typeof secondsLeft !== 'number' ||
    typeof requiredHits !== 'number' ||
    typeof hits !== 'number' ||
    typeof nextKey !== 'number' ||
    typeof maxKeystrokesPerSecond !== 'number' ||
    (outcome !== 'running' && outcome !== 'succeeded' && outcome !== 'failed') ||
    href === null
  ) {
    throw unreadable();
  }
  return {
    id: challengeId,
    href,
    secondsLeft,
    requiredHits,
    hits,
    nextKey,
    maxKeystrokesPerSecond,
    outcome,
    cooldownSeconds: typeof cooldownSeconds === 'number' ? cooldownSeconds : null,
    sendKeys: findAction(entity, 'send-keys'),
    giveUp: findAction(entity, 'give-up'),
  };
}

function readRunning({ href, properties }: SirenEntity): RunningChallenge {
  const { target, targetId, secondsLeft } = properties ?? {};
  if (
    href === undefined ||
    typeof target !== 'string' ||
    typeof targetId !== 'string' ||
    typeof secondsLeft !== 'number'
  ) {
    throw unreadable();
  }
  return { href, target: { kind: target, id: targetId }, secondsLeft };
}
