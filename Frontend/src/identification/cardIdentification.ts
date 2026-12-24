import type { ComponentType } from 'react';
import { ApiError, type ApiClient } from '../api/client';
import type { SirenAction, SirenEntity } from '../api/siren';
import { linkHref, resolveApiAddress } from '../device/deviceApi';
import type { MessageKey } from '../i18n/messages';
import { findAction } from '../networks/characterSession';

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
  /** The server's action that identifies a scanned card. */
  readonly actionName: string;
  readonly words: {
    readonly title: MessageKey;
    readonly scan: MessageKey;
    readonly scanAnother: MessageKey;
    readonly usedUp: MessageKey;
  };
  /** Reads the server's answer; it throws an `ApiError` when it cannot. */
  readonly read: (entity: SirenEntity) => Card;
  /** Shows the facts of a card, each as a `Fact`. */
  readonly Facts: ComponentType<{ readonly card: Card }>;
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

/** @param code What the scanner read; the server tells whether it is the QR code of the right kind of card. */
export async function identifyCard<Card extends IdentifiedCard>(
  client: ApiClient,
  action: SirenAction,
  code: string,
  read: (entity: SirenEntity) => Card,
): Promise<Card> {
  const entity = await client.submitAction(action, { code }, { mayGiveUp: true });
  if (entity === null) {
    throw unreadable();
  }
  return read(entity);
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
