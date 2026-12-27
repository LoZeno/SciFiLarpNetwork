import type { ComponentType } from 'react';
import { ApiError, type ApiClient } from '../api/client';
import type { SirenAction, SirenEntity } from '../api/siren';
import { linkHref, resolveApiAddress } from '../device/deviceApi';
import type { MessageKey } from '../i18n/messages';
import { findAction } from '../networks/characterSession';
import type { CodeStart, WaitedRun } from '../waiting/useWaitedResult';

/** What a player learns of anything on a scanned card. */
export interface IdentifiedCard {
  readonly name: string;
  readonly typeName: string;
  readonly description: string | null;
  readonly effect: string | null;
  /** A date without a time, such as `2027-05-01`. */
  readonly expiresOn: string | null;
  /** The scanned card is deactivated. */
  readonly isUsedUp: boolean;
  /** Where the browser loads the picture; `null` without one. */
  readonly pictureAddress: string | null;
}

/** One kind of card that has its own identification screen, such as item cards. */
export interface CardKind<Card extends IdentifiedCard> {
  /** The relation the session links the screen by. */
  readonly relation: string;
  /** The server's action that starts to identify a scanned card. */
  readonly actionName: string;
  /** The class of the card in a complete identification. */
  readonly cardClass: string;
  readonly words: {
    readonly title: MessageKey;
    readonly scan: MessageKey;
    readonly usedUp: MessageKey;
  };
  /** Reads the server's answer; it throws an `ApiError` when it cannot. */
  readonly read: (entity: SirenEntity) => Card;
  /** Shows the facts of a card, each as a `Fact`. */
  readonly Facts: ComponentType<{ readonly card: Card }>;
}

export interface CardIdentification<Card extends IdentifiedCard> extends WaitedRun {
  /** `null` while the identification runs. */
  readonly card: Card | null;
}

/** Reads the action that identifies a card. */
export async function loadIdentification(
  client: ApiClient,
  href: string,
  actionName: string,
): Promise<SirenAction> {
  const identify = findAction(await client.getResource(href), actionName);
  if (identify === null) {
    throw unreadable();
  }
  return identify;
}

/** The server's answer to a start says only how long it takes, unless there is no wait. */
export async function startIdentification(
  client: ApiClient,
  action: SirenAction,
  { requestId, code }: CodeStart,
): Promise<SirenEntity> {
  const entity = await client.submitAction(action, { requestId, code }, { mayGiveUp: true });
  if (entity === null) {
    throw unreadable();
  }
  return entity;
}

export function readIdentification<Card extends IdentifiedCard>(
  entity: SirenEntity,
  { cardClass, read }: CardKind<Card>,
): CardIdentification<Card> {
  const href = linkHref(entity, 'self');
  const secondsLeft = entity.properties?.secondsLeft;
  const sent = entity.entities?.find((part) => part.class?.includes(cardClass));
  const stop = findAction(entity, 'stop-identification');
  if (href === null || typeof secondsLeft !== 'number' || (sent === undefined && stop === null)) {
    throw unreadable();
  }
  return { href, secondsLeft, card: sent === undefined ? null : read(sent), stop };
}

/** Reads what every kind of card has in common. */
export function readIdentifiedCard(entity: SirenEntity, pictureRelation: string): IdentifiedCard {
  const { name, typeName, description, effect, expiresOn, isUsedUp } = entity.properties ?? {};
  if (typeof name !== 'string' || typeof typeName !== 'string' || typeof isUsedUp !== 'boolean') {
    throw unreadable();
  }
  const picture = linkHref(entity, pictureRelation);
  return {
    name,
    typeName,
    description: typeof description === 'string' ? description : null,
    effect: typeof effect === 'string' ? effect : null,
    expiresOn: typeof expiresOn === 'string' ? expiresOn : null,
    isUsedUp,
    pictureAddress: picture === null ? null : resolveApiAddress(picture),
  };
}

export function unreadable(): ApiError {
  return new ApiError(500, 'errors.requestFailed');
}
