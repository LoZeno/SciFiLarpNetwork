import { ApiError, type ApiClient } from '../api/client';
import type { RecordCommand } from '../api/clientRequests';
import { characterProductsRelation, type SirenAction, type SirenEntity } from '../api/siren';
import { linkHref } from '../device/deviceApi';
import { unreadable } from '../identification/cardIdentification';
import { readItem, type IdentifiedItem } from '../items/identifiedItem';
import { findAction } from '../networks/characterSession';
import { readSubstance, type IdentifiedSubstance } from '../substances/identifiedSubstance';

/** One workbench as the server offers it to the character (WEBFORM-23). */
export interface Workbench {
  /** A mix that makes nothing uses up its cards, which the player is told before making anything. */
  readonly failureUsesUpCards: boolean;
  readonly maximumCards: number;
  readonly productsHref: string;
  readonly readCard: SirenAction;
  readonly start: SirenAction;
  readonly closeStart: SirenAction;
}

/** One card on the bench. The name is only shown: the server works out the mix from the cards themselves. */
export interface BenchCard {
  readonly cardId: string;
  readonly name: string;
  /** The server said that the card was used up elsewhere after it came on the bench. */
  readonly isUsedUp: boolean;
}

/** What a mix made: a substance at the labs, an item at the technical workbench. */
export type MadeProduct =
  | { readonly kind: 'substance'; readonly card: IdentifiedSubstance }
  | { readonly kind: 'item'; readonly card: IdentifiedItem };

/** What came of an attempt once its wait is over. */
export type AttemptOutcome =
  | {
      readonly kind: 'made';
      readonly product: MadeProduct;
      readonly pickupCode: string;
    }
  | { readonly kind: 'beyondSkill' | 'nothingMade' | 'nothingMadeUsedUp' };

export interface WorkbenchAttempt {
  /** How long the server still waits, by its own clock. */
  readonly secondsLeft: number;
  /** `null` while the attempt runs. */
  readonly outcome: AttemptOutcome | null;
  /** Both actions are `null` once the attempt is complete. */
  readonly getResult: SirenAction | null;
  readonly cancel: SirenAction | null;
}

export async function loadWorkbench(client: ApiClient, href: string): Promise<Workbench> {
  const entity = await client.getResource(href);
  const { failureUsesUpCards, maximumCards } = entity.properties ?? {};
  const productsHref = linkHref(entity, characterProductsRelation);
  const readCard = findAction(entity, 'read-card');
  const start = findAction(entity, 'start-attempt');
  const closeStart = findAction(entity, 'close-start');
  if (
    typeof failureUsesUpCards !== 'boolean' ||
    typeof maximumCards !== 'number' ||
    productsHref === null ||
    readCard === null ||
    start === null ||
    closeStart === null
  ) {
    throw unreadable();
  }
  return { failureUsesUpCards, maximumCards, productsHref, readCard, start, closeStart };
}

/** Refuses a start when a mix that makes nothing now uses up its cards and the player was not told. */
export const failureNowUsesUpCards = 'errors.failureNowUsesUpCards';

/** Asks what a scanned or typed card is, before it goes on the bench. */
export async function readBenchCard(
  client: ApiClient,
  { readCard }: Workbench,
  code: string,
  bench: readonly BenchCard[],
): Promise<BenchCard> {
  const entity = await client.submitAction(
    readCard,
    { code, benchCardIds: idsOf(bench) },
    { mayGiveUp: true },
  );
  const { cardId, name } = entity?.properties ?? {};
  if (typeof cardId !== 'string' || typeof name !== 'string') {
    throw unreadable();
  }
  return { cardId, name, isUsedUp: false };
}

export function idsOf(bench: readonly BenchCard[]): readonly string[] {
  return bench.map(({ cardId }) => cardId);
}

/** The start of an attempt; the same cards after a lost answer make the same command, so it repeats the same start. */
export function startCommand(
  { start }: Workbench,
  cardIds: readonly string[],
  sawFailureWarning: boolean,
): RecordCommand {
  const values = { cardIds, sawFailureWarning };
  return { kind: 'start', subject: start.href, action: start, values };
}

/** @returns the closed start's answer when it had started an attempt, which can then be cancelled; otherwise `null`. */
export async function closeStartRequest(
  client: ApiClient,
  action: SirenAction,
  _kind: string,
  requestId: string,
): Promise<SirenEntity | null> {
  const closed = await client.submitAction(action, { requestId }, { mayGiveUp: true });
  return closed === null || cancelActionOf(closed) === null ? null : closed;
}

/** Completes the attempt once its wait is over; before that the answer says how long is left. */
export async function askForResult(
  client: ApiClient,
  { getResult }: WorkbenchAttempt,
): Promise<WorkbenchAttempt> {
  const entity =
    getResult === null ? null : await client.submitAction(getResult, {}, { mayGiveUp: true });
  if (entity === null) {
    throw unreadable();
  }
  return readAttempt(entity);
}

/**
 * Cancels a running attempt. One that cannot be cancelled expires by itself and uses up nothing, so a failure is not
 * reported.
 *
 * @returns whether the server answered, so the attempt can no longer complete.
 */
export async function cancelAttempt(
  client: ApiClient,
  cancel: SirenAction | null,
): Promise<boolean> {
  if (cancel === null) {
    return false;
  }
  try {
    await client.submitAction(cancel, {}, { mayGiveUp: true });
    return true;
  } catch {
    return false;
  }
}

export function cancelActionOf(entity: SirenEntity): SirenAction | null {
  return findAction(entity, 'cancel-attempt');
}

/** The cards that a refusal names as used up elsewhere. */
export function usedUpCardIds(error: unknown): readonly string[] {
  return error instanceof ApiError && error.code === 'errors.benchCardUsedUp'
    ? (error.details.cardIds ?? [])
    : [];
}

export function readAttempt(entity: SirenEntity): WorkbenchAttempt {
  const secondsLeft = entity.properties?.secondsLeft;
  const outcome = readOutcome(entity);
  const getResult = findAction(entity, 'get-result');
  if (typeof secondsLeft !== 'number' || (outcome === null && getResult === null)) {
    throw unreadable();
  }
  return { secondsLeft, outcome, getResult, cancel: cancelActionOf(entity) };
}

function readProduct({ entities = [] }: SirenEntity): MadeProduct {
  const ofClass = (name: string) => entities.find((entry) => entry.class?.includes(name));
  const substance = ofClass('identified-substance');
  if (substance !== undefined) {
    return { kind: 'substance', card: readSubstance(substance) };
  }
  const item = ofClass('identified-item');
  if (item === undefined) {
    throw unreadable();
  }
  return { kind: 'item', card: readItem(item) };
}

function readOutcome(entity: SirenEntity): AttemptOutcome | null {
  const { outcome, pickupCode } = entity.properties ?? {};
  switch (outcome) {
    case undefined:
    case null:
      return null;
    case 'beyondSkill':
    case 'nothingMade':
    case 'nothingMadeUsedUp':
      return { kind: outcome };
    case 'made': {
      if (typeof pickupCode !== 'string') {
        throw unreadable();
      }
      return { kind: 'made', product: readProduct(entity), pickupCode };
    }
    default:
      throw unreadable();
  }
}
