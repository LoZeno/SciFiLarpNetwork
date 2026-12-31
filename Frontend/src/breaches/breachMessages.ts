import type { ApiClient } from '../api/client';
import { mediaContentRelation, type SirenAction, type SirenEntity } from '../api/siren';
import { readContentBlocks, type ContentBlock } from '../content/contentBlocks';
import { linkHref } from '../device/deviceApi';
import type { ListPage } from '../hud/ListPaging';
import { unreadable } from '../identification/cardIdentification';
import { findAction } from '../networks/characterSession';

/** Who is on the other side of a message of a breached inbox, and when it was sent. */
interface MessageOrigin {
  /** The message in this view of this inbox. In another place, the same message has another one. */
  readonly placeId: string;
  /** The sender of a received message, which never shows its other recipients, or the recipients of a sent one. */
  readonly addresses: readonly string[];
  readonly sentAtUtc: string;
  /** The owner of the inbox hid it from this view. */
  readonly isHidden: boolean;
}

export interface BreachMessage extends MessageOrigin {
  /** `null` for a locked message, of which nothing more may show. */
  readonly title: string | null;
  /** The level of the lock, only while the game shows levels to hackers (SPEC-26). */
  readonly encryptionLevel: number | null;
}

/** One page of a view of an open inbox, newest first (WEBFORM-12). */
export interface BreachMessagePage extends ListPage {
  readonly messages: readonly BreachMessage[];
}

export interface BreachAttachment {
  readonly attachmentId: string;
  readonly title: string;
  readonly bodyBlocks: readonly ContentBlock[];
  readonly copyToDatapad: SirenAction;
}

export interface OpenBreachMessage extends MessageOrigin {
  readonly title: string;
  readonly bodyBlocks: readonly ContentBlock[];
  readonly attachments: readonly BreachAttachment[];
  readonly mediaContent: string | null;
  readonly copyToDatapad: SirenAction;
  /** Offered until the hacker has seen the hacked message decode, once in a breach. */
  readonly markDecoded: SirenAction | null;
}

export async function loadBreachMessages(
  client: ApiClient,
  viewHref: string,
  pageNumber: number,
): Promise<BreachMessagePage> {
  const entity = await client.getResource(`${viewHref}?page=${pageNumber}`);
  const { pageNumber: shown, pageCount } = entity.properties ?? {};
  if (typeof shown !== 'number' || typeof pageCount !== 'number') {
    throw unreadable();
  }
  return {
    pageNumber: shown,
    pageCount,
    messages: (entity.entities ?? []).flatMap(readMessage),
    hasPrevious: linkHref(entity, 'prev') !== null,
    hasNext: linkHref(entity, 'next') !== null,
  };
}

/**
 * Reads an open message. Only the first time goes to the hacking log, so asking again does no harm. After a reload the
 * message may be on another page of the list, so it is asked for by its own address.
 */
export async function openBreachMessage(
  client: ApiClient,
  inboxHref: string,
  placeId: string,
): Promise<OpenBreachMessage> {
  const entity = await client.submitAction(
    {
      name: 'open-message',
      title: '',
      href: `${inboxHref}/messages/${encodeURIComponent(placeId)}/open`,
      method: 'POST',
      type: 'application/json',
    },
    {},
    { mayGiveUp: true },
  );
  const origin = entity === null ? null : readOrigin(entity);
  const { title, bodyBlocks } = entity?.properties ?? {};
  const copyToDatapad = entity === null ? null : findAction(entity, 'copy-to-datapad');
  if (entity === null || origin === null || typeof title !== 'string' || copyToDatapad === null) {
    throw unreadable();
  }
  return {
    ...origin,
    title,
    bodyBlocks: readContentBlocks(bodyBlocks),
    attachments: (entity.entities ?? []).flatMap(readAttachment),
    mediaContent: linkHref(entity, mediaContentRelation),
    copyToDatapad,
    markDecoded: findAction(entity, 'mark-decoded'),
  };
}

function readMessage(entity: SirenEntity): readonly BreachMessage[] {
  const origin = readOrigin(entity);
  const { title, isLocked, level } = entity.properties ?? {};
  return origin === null
    ? []
    : [
        {
          ...origin,
          title: isLocked !== true && typeof title === 'string' ? title : null,
          encryptionLevel: typeof level === 'number' ? level : null,
        },
      ];
}

function readOrigin({ properties }: SirenEntity): MessageOrigin | null {
  const { placeId, addresses, sentAtUtc, isHidden } = properties ?? {};
  return typeof placeId === 'string' && Array.isArray(addresses) && typeof sentAtUtc === 'string'
    ? {
        placeId,
        addresses: addresses.filter((address): address is string => typeof address === 'string'),
        sentAtUtc,
        isHidden: isHidden === true,
      }
    : null;
}

function readAttachment(entity: SirenEntity): readonly BreachAttachment[] {
  const { attachmentId, title, bodyBlocks } = entity.properties ?? {};
  const copyToDatapad = findAction(entity, 'copy-to-datapad');
  return typeof attachmentId === 'string' && typeof title === 'string' && copyToDatapad !== null
    ? [{ attachmentId, title, bodyBlocks: readContentBlocks(bodyBlocks), copyToDatapad }]
    : [];
}
