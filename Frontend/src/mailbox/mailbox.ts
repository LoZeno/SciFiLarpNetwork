import { ApiError, type ApiClient } from '../api/client';
import {
  mailboxInboxRelation,
  mailboxSentRelation,
  type SirenAction,
  type SirenEntity,
} from '../api/siren';
import { readContentBlocks, type ContentBlock } from '../content/contentBlocks';
import { linkHref } from '../device/deviceApi';
import { findAction } from '../networks/characterSession';
import { readLessProtectedCopy, type LessProtectedCopy } from '../storage/lessProtectedCopy';

export type MailboxView = 'inbox' | 'sent';

/** The signed-in character's mailbox on the signed-in network (WEBFORM-33). */
export interface Mailbox {
  readonly unreadCount: number;
  /** The level of the inbox itself, above every message in it; 0 while it is not protected. */
  readonly protectionLevel: number;
  readonly maximumTitleLength: number;
  readonly maximumRecipients: number;
  readonly maximumAttachments: number;
  readonly viewHrefs: Readonly<Record<MailboxView, string>>;
  readonly send: SirenAction;
  /** Asks for a helper for **Encrypt and send**; the draft it carries is only checked. */
  readonly requestEncryption: SirenAction;
  readonly requestInboxEncryption: SirenAction;
  readonly encryptInbox: SirenAction;
  readonly close: SirenAction;
}

/** The level of an encrypted message, fixed when it was sent; 0 for one sent without encryption. */
interface Encryptable {
  readonly encryptionLevel: number;
}

export interface ReceivedSummary extends Encryptable {
  readonly view: 'inbox';
  readonly messageId: string;
  readonly title: string;
  readonly senderAddress: string;
  readonly sentAtUtc: string;
  readonly isRead: boolean;
}

export interface SentSummary extends Encryptable {
  readonly view: 'sent';
  readonly messageId: string;
  readonly title: string;
  readonly recipientAddresses: readonly string[];
  readonly sentAtUtc: string;
}

export type MessageSummary = ReceivedSummary | SentSummary;

/** One page of a view, newest first. */
export interface MessagePage {
  readonly pageNumber: number;
  readonly pageCount: number;
  readonly messages: readonly MessageSummary[];
  readonly hasPrevious: boolean;
  readonly hasNext: boolean;
}

export interface Attachment {
  readonly attachmentId: string;
  readonly title: string;
  readonly bodyBlocks: readonly ContentBlock[];
  readonly save: SirenAction;
}

interface MessageDetails extends Encryptable {
  readonly messageId: string;
  readonly href: string;
  readonly title: string;
  readonly sentAtUtc: string;
  readonly bodyBlocks: readonly ContentBlock[];
  readonly attachments: readonly Attachment[];
  readonly hide: SirenAction;
  readonly save: SirenAction;
  /** What to warn about before the message or one of its attachments is saved to the Storage. */
  readonly lessProtectedCopy: LessProtectedCopy | null;
}

export interface ReceivedMessage extends MessageDetails {
  readonly view: 'inbox';
  readonly senderAddress: string;
  /** The name of the sender's inbox, which **Add to contacts** fills in; never the character's name. */
  readonly senderInboxName: string;
  readonly isRead: boolean;
  readonly markRead: SirenAction;
  readonly reply: SirenAction;
  readonly addToContacts: SirenAction;
}

export interface SentMessage extends MessageDetails {
  readonly view: 'sent';
  readonly recipientAddresses: readonly string[];
}

export type OpenMessage = ReceivedMessage | SentMessage;

export async function loadMailbox(client: ApiClient, href: string): Promise<Mailbox> {
  return readMailbox(await client.getResource(href));
}

/** The mailbox as the server sent it, also in the answer to marking a message read or hiding one. */
export function readMailbox(entity: SirenEntity): Mailbox {
  const {
    unreadCount,
    protectionLevel,
    maximumTitleLength,
    maximumRecipients,
    maximumAttachments,
  } = entity.properties ?? {};
  const inbox = linkHref(entity, mailboxInboxRelation);
  const sent = linkHref(entity, mailboxSentRelation);
  if (
    typeof unreadCount !== 'number' ||
    typeof protectionLevel !== 'number' ||
    typeof maximumTitleLength !== 'number' ||
    typeof maximumRecipients !== 'number' ||
    typeof maximumAttachments !== 'number' ||
    inbox === null ||
    sent === null
  ) {
    throw unreadable();
  }
  return {
    unreadCount,
    protectionLevel,
    maximumTitleLength,
    maximumRecipients,
    maximumAttachments,
    viewHrefs: { inbox, sent },
    send: requiredAction(entity, 'send-message'),
    requestEncryption: requiredAction(entity, 'request-message-encryption'),
    requestInboxEncryption: requiredAction(entity, 'request-inbox-encryption'),
    encryptInbox: requiredAction(entity, 'encrypt-inbox'),
    close: requiredAction(entity, 'close-request'),
  };
}

/**
 * The address of a page of a view, and of a message in it. They are kept in the page's own address, so a reload opens
 * the same page and message.
 */
export function pageHref(mailbox: Mailbox, view: MailboxView, pageNumber: number): string {
  return `${mailbox.viewHrefs[view]}?page=${pageNumber}`;
}

export function messageHref(mailbox: Mailbox, view: MailboxView, messageId: string): string {
  return `${mailbox.viewHrefs[view]}/${encodeURIComponent(messageId)}`;
}

export async function loadMessagePage(
  client: ApiClient,
  mailbox: Mailbox,
  view: MailboxView,
  pageNumber: number,
): Promise<MessagePage> {
  const entity = await client.getResource(pageHref(mailbox, view, pageNumber));
  const { pageNumber: shown, pageCount } = entity.properties ?? {};
  if (typeof shown !== 'number' || typeof pageCount !== 'number') {
    throw unreadable();
  }
  return {
    pageNumber: shown,
    pageCount,
    messages: (entity.entities ?? []).flatMap((item): readonly MessageSummary[] =>
      view === 'inbox' ? readReceived(item) : readSent(item),
    ),
    hasPrevious: linkHref(entity, 'prev') !== null,
    hasNext: linkHref(entity, 'next') !== null,
  };
}

export async function loadMessage(client: ApiClient, href: string): Promise<OpenMessage> {
  const entity = await client.getResource(href);
  const { messageId, title, sentAtUtc, bodyBlocks } = entity.properties ?? {};
  if (typeof messageId !== 'string' || typeof title !== 'string' || typeof sentAtUtc !== 'string') {
    throw unreadable();
  }
  const details: MessageDetails = {
    messageId,
    href,
    title,
    sentAtUtc,
    encryptionLevel: encryptionLevel(entity),
    bodyBlocks: readContentBlocks(bodyBlocks),
    attachments: (entity.entities ?? []).flatMap(readAttachment),
    hide: requiredAction(entity, 'hide-message'),
    save: requiredAction(entity, 'save-to-storage'),
    lessProtectedCopy: readLessProtectedCopy(entity),
  };
  return entity.class?.includes('received-message')
    ? readReceivedDetails(entity, details)
    : { ...details, view: 'sent', recipientAddresses: addresses(entity) };
}

/** Marks a received message read; marking it again changes nothing, so it carries no client request id. */
export async function markRead(client: ApiClient, action: SirenAction): Promise<Mailbox> {
  const entity = await client.submitAction(action, {}, { mayGiveUp: true });
  if (entity === null) {
    throw unreadable();
  }
  return readMailbox(entity);
}

const replyPrefix = 'Re: ';

/**
 * The title a reply starts with: `Re: ` and the answered title, without a second prefix when it already starts with
 * one in any case, cut to what a title may hold, as the Management application does.
 */
export function replyTitle(title: string, maximumLength: number): string {
  const full = /^re:/i.test(title) ? title : `${replyPrefix}${title}`;
  if (full.length <= maximumLength) {
    return full;
  }
  const cut = full.slice(0, maximumLength);
  return /[\uD800-\uDBFF]$/.test(cut) ? cut.slice(0, -1) : cut;
}

function readReceivedDetails(entity: SirenEntity, details: MessageDetails): ReceivedMessage {
  const { senderAddress, senderInboxName, isRead } = entity.properties ?? {};
  if (
    typeof senderAddress !== 'string' ||
    typeof senderInboxName !== 'string' ||
    typeof isRead !== 'boolean'
  ) {
    throw unreadable();
  }
  return {
    ...details,
    view: 'inbox',
    senderAddress,
    senderInboxName,
    isRead,
    markRead: requiredAction(entity, 'mark-read'),
    reply: requiredAction(entity, 'reply'),
    addToContacts: requiredAction(entity, 'add-to-contacts'),
  };
}

function readReceived(entity: SirenEntity): readonly ReceivedSummary[] {
  const { messageId, title, senderAddress, sentAtUtc, isRead } = entity.properties ?? {};
  return typeof messageId === 'string' &&
    typeof title === 'string' &&
    typeof senderAddress === 'string' &&
    typeof sentAtUtc === 'string'
    ? [
        {
          view: 'inbox',
          messageId,
          title,
          senderAddress,
          sentAtUtc,
          encryptionLevel: encryptionLevel(entity),
          isRead: isRead === true,
        },
      ]
    : [];
}

function readSent(entity: SirenEntity): readonly SentSummary[] {
  const { messageId, title, sentAtUtc } = entity.properties ?? {};
  return typeof messageId === 'string' && typeof title === 'string' && typeof sentAtUtc === 'string'
    ? [
        {
          view: 'sent',
          messageId,
          title,
          sentAtUtc,
          encryptionLevel: encryptionLevel(entity),
          recipientAddresses: addresses(entity),
        },
      ]
    : [];
}

function readAttachment(entity: SirenEntity): readonly Attachment[] {
  if (!entity.class?.includes('attachment')) {
    return [];
  }
  const { attachmentId, title, bodyBlocks } = entity.properties ?? {};
  const save = findAction(entity, 'save-to-storage');
  return typeof attachmentId === 'string' && typeof title === 'string' && save !== null
    ? [{ attachmentId, title, bodyBlocks: readContentBlocks(bodyBlocks), save }]
    : [];
}

function encryptionLevel({ properties }: SirenEntity): number {
  return typeof properties?.encryptionLevel === 'number' ? properties.encryptionLevel : 0;
}

function addresses(entity: SirenEntity): readonly string[] {
  const { recipientAddresses } = entity.properties ?? {};
  return Array.isArray(recipientAddresses)
    ? recipientAddresses.filter((address): address is string => typeof address === 'string')
    : [];
}

function requiredAction(entity: SirenEntity, name: string): SirenAction {
  const action = findAction(entity, name);
  if (action === null) {
    throw unreadable();
  }
  return action;
}

function unreadable(): ApiError {
  return new ApiError(500, 'errors.requestFailed');
}
