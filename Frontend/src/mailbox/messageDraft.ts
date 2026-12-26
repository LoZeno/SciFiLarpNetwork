import { ApiError, type ActionValue } from '../api/client';
import { newRequestId } from '../api/clientRequests';
import type { SirenAction } from '../api/siren';
import type { ContactSummary } from '../contacts/contacts';
import type { EncryptionRequest } from '../encryption/encryptionRequest';
import { replyTitle, type Mailbox, type ReceivedMessage } from './mailbox';

export type Recipient =
  | { readonly kind: 'typed'; readonly key: number; readonly address: string }
  /** A contact as the draft showed it; one with a link version follows an inbox and is sent as the contact. */
  | {
      readonly kind: 'contact';
      readonly key: number;
      readonly contactId: string;
      readonly name: string;
      readonly address: string;
      readonly linkVersion: number | null;
    }
  /**
   * The sender of the answered message, as long as the player has not edited it: the server takes the sender's inbox
   * from that message, so the reply arrives even after a rename, and no address is sent for it.
   */
  | { readonly kind: 'replySender'; readonly key: number; readonly address: string };

export interface DraftAttachment {
  readonly fileId: string;
  readonly title: string;
  /** The highest level on the file's path, as this client last read it. */
  readonly level: number;
}

/** Where the session's memory keeps the unsent message. */
export const mailboxDraftKey = 'mailbox.draft';

/** An unsent message. It lives only in the session's memory, never in browser storage (WEBFORM-33). */
export interface MessageDraft {
  /** Tells this draft from one written after it, so a late answer to its send changes only this one. */
  readonly draftId: string;
  readonly send: SirenAction;
  readonly replyToMessageId: string | null;
  readonly recipients: readonly Recipient[];
  readonly title: string;
  /** The title a reply was given, which is not something the player wrote. */
  readonly filledTitle: string;
  readonly body: string;
  readonly attachments: readonly DraftAttachment[];
  /** What the last refusal named, so the draft marks it until the player removes or changes it. */
  readonly marks: DraftMarks;
  /** The first send of this draft, whose answer was lost, turned out to be sent; the player decides what follows. */
  readonly alreadySent: boolean;
  /** What the player pressed when that turned out, so a yes never sends without the encryption they asked for. */
  readonly wantsEncryption: boolean;
  /** The encryption request of **Encrypt and send**, kept while the player goes back to the message. */
  readonly encryption: EncryptionRequest | null;
  readonly nextKey: number;
}

export interface DraftMarks {
  readonly contactIds: readonly string[];
  readonly fileIds: readonly string[];
  readonly addresses: readonly string[];
}

const noMarks: DraftMarks = { contactIds: [], fileIds: [], addresses: [] };

export function newDraft(mailbox: Mailbox): MessageDraft {
  return {
    draftId: newRequestId(),
    send: mailbox.send,
    replyToMessageId: null,
    recipients: [{ kind: 'typed', key: 0, address: '' }],
    title: '',
    filledTitle: '',
    body: '',
    attachments: [],
    marks: noMarks,
    alreadySent: false,
    wantsEncryption: false,
    encryption: null,
    nextKey: 1,
  };
}

export function replyDraft(mailbox: Mailbox, message: ReceivedMessage): MessageDraft {
  const title = replyTitle(message.title, mailbox.maximumTitleLength);
  return {
    ...newDraft(mailbox),
    send: message.reply,
    replyToMessageId: message.messageId,
    recipients: [{ kind: 'replySender', key: 0, address: message.senderAddress }],
    title,
    filledTitle: title,
  };
}

/** Whether the player has written anything worth keeping; what a reply filled in does not count. */
export function hasContent(draft: MessageDraft): boolean {
  return (
    draft.title.trim() !== draft.filledTitle.trim() ||
    draft.body.trim() !== '' ||
    draft.attachments.length > 0 ||
    draft.recipients.some(
      (recipient) => recipient.kind !== 'replySender' && recipient.address.trim() !== '',
    )
  );
}

export function addTypedRecipient(draft: MessageDraft): MessageDraft {
  return {
    ...draft,
    recipients: [...draft.recipients, { kind: 'typed', key: draft.nextKey, address: '' }],
    nextKey: draft.nextKey + 1,
  };
}

/** Editing the reply's recipient makes it a typed address, which is sent as typed. */
export function editRecipient(draft: MessageDraft, key: number, address: string): MessageDraft {
  return {
    ...draft,
    recipients: draft.recipients.map((recipient) =>
      recipient.key === key ? { kind: 'typed', key, address } : recipient,
    ),
  };
}

export function removeRecipient(draft: MessageDraft, key: number): MessageDraft {
  return { ...draft, recipients: draft.recipients.filter((recipient) => recipient.key !== key) };
}

/**
 * Adds a contact as the list shows it now, in place of an empty address field. Choosing a contact again replaces it,
 * with its mark cleared, so a changed contact is sent as it is now.
 */
export function pickContact(draft: MessageDraft, contact: ContactSummary): MessageDraft {
  const others = draft.recipients.filter(
    (recipient) =>
      !(recipient.kind === 'contact' && recipient.contactId === contact.contactId) &&
      !(recipient.kind === 'typed' && recipient.address === ''),
  );
  return {
    ...draft,
    recipients: [
      ...others,
      {
        kind: 'contact',
        key: draft.nextKey,
        contactId: contact.contactId,
        name: contact.name,
        address: contact.address,
        linkVersion: contact.linkVersion,
      },
    ],
    marks: {
      ...draft.marks,
      contactIds: draft.marks.contactIds.filter((contactId) => contactId !== contact.contactId),
    },
    nextKey: draft.nextKey + 1,
  };
}

export function attach(draft: MessageDraft, file: DraftAttachment): MessageDraft {
  return draft.attachments.some(({ fileId }) => fileId === file.fileId)
    ? draft
    : {
        ...draft,
        attachments: [...draft.attachments, file],
        marks: {
          ...draft.marks,
          fileIds: draft.marks.fileIds.filter((fileId) => fileId !== file.fileId),
        },
      };
}

export function detach(draft: MessageDraft, fileId: string): MessageDraft {
  return { ...draft, attachments: draft.attachments.filter((file) => file.fileId !== fileId) };
}

/** The attached files that are more protected where they are than in a message of this level. */
export function attachmentsAbove(
  { attachments }: MessageDraft,
  level: number,
): readonly DraftAttachment[] {
  return attachments.filter((file) => file.level > level);
}

/** The levels the draft shows, which the server compares with the levels now. */
export function shownLevels({ attachments }: MessageDraft): Readonly<Record<string, ActionValue>> {
  return attachments.length === 0
    ? {}
    : { attachmentLevels: attachments.map(({ fileId, level }) => ({ fileId, level })) };
}

/** The send request for the draft as it is now, without its client request id. */
export function sendValues(draft: MessageDraft): Readonly<Record<string, ActionValue>> {
  const addresses = draft.recipients.flatMap((recipient) => {
    if (recipient.kind === 'typed') {
      const address = recipient.address.trim();
      return address === '' ? [] : [address];
    }
    return recipient.kind === 'contact' && recipient.linkVersion === null
      ? [recipient.address]
      : [];
  });
  const contacts = draft.recipients.flatMap((recipient) =>
    recipient.kind === 'contact' && recipient.linkVersion !== null
      ? [{ contactId: recipient.contactId, linkVersion: recipient.linkVersion }]
      : [],
  );
  const fileIds = draft.attachments.map(({ fileId }) => fileId);
  return {
    ...(addresses.length === 0 ? {} : { addresses }),
    toReplySender: draft.recipients.some((recipient) => recipient.kind === 'replySender'),
    title: draft.title,
    body: draft.body,
    ...(draft.replyToMessageId === null ? {} : { replyToMessageId: draft.replyToMessageId }),
    ...(contacts.length === 0 ? {} : { contacts }),
    ...(fileIds.length === 0 ? {} : { attachmentFileIds: fileIds }),
  };
}

/** An attached file is more protected now than the draft showed. */
export const attachmentLevelsChangedCode = 'errors.attachmentLevelsChanged';

const markedBy: Readonly<Record<string, { key: keyof DraftMarks; detail: string }>> = {
  'errors.contactNotFound': { key: 'contactIds', detail: 'contactIds' },
  'errors.attachmentNotFound': { key: 'fileIds', detail: 'fileIds' },
  'errors.invalidAddresses': { key: 'addresses', detail: 'addresses' },
};

/** Marks what a refused send named; every other refusal leaves the marks of the last one. */
export function markRefusal(draft: MessageDraft, error: unknown): MessageDraft {
  const marked = error instanceof ApiError ? markedBy[error.code] : undefined;
  return marked === undefined || !(error instanceof ApiError)
    ? draft
    : { ...draft, marks: { ...noMarks, [marked.key]: error.details[marked.detail] ?? [] } };
}

export function isMarked(draft: MessageDraft, recipient: Recipient): boolean {
  return recipient.kind === 'contact'
    ? draft.marks.contactIds.includes(recipient.contactId)
    : draft.marks.addresses.includes(recipient.address.trim());
}
