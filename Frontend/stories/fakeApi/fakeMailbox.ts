import {
  characterSessionRelation,
  liveUpdatesRelation,
  mailboxInboxRelation,
  mailboxRelation,
  mailboxSentRelation,
} from '../../src/api/siren';
import {
  contactsPath,
  fakeBlocks,
  type FakeContacts,
  type FakeSender,
  type Interruption,
} from './fakeContacts';
import type { FakeEncryption } from './fakeEncryption';
import { isAsShown, type FakeStorage } from './fakeStorage';
import { HeldAnswers } from './heldAnswers';
import { errorResponse, livePath, sessionPath, sirenResponse } from './sirenResources';

export const mailboxPath = '/api/v1/device/mailbox';

/** Offered on the character session of a character with an open inbox. */
export const mailboxFeature = {
  relation: mailboxRelation,
  title: 'Messages',
  href: mailboxPath,
};

export interface FakeAttachment {
  readonly attachmentId: string;
  readonly title: string;
  readonly body: string;
}

/** A message in the character's Inbox or Sent view. */
export interface FakeMessage {
  readonly messageId: string;
  readonly view: 'inbox' | 'sent';
  readonly title: string;
  readonly body: string;
  /** The sender's inbox address now, and its name; only for a received message. */
  readonly senderAddress: string;
  readonly senderInboxName: string;
  /** The addresses as sent; only for a sent message. */
  readonly recipientAddresses: readonly string[];
  readonly sentAtUtc: string;
  readonly isRead: boolean;
  readonly attachments: readonly FakeAttachment[];
  readonly hidden?: boolean;
  /** Not encrypted when left out. */
  readonly encryptionLevel?: number;
}

export function receivedMessage(values: Partial<FakeMessage> = {}): FakeMessage {
  return {
    messageId: 'message-supply',
    view: 'inbox',
    title: 'Supply run',
    body: 'Meet at the **dock** at dawn.',
    senderAddress: '#vex@public',
    senderInboxName: 'vex',
    recipientAddresses: [],
    sentAtUtc: '2026-06-01T09:30:00Z',
    isRead: false,
    attachments: [],
    ...values,
  };
}

export function sentMessage(values: Partial<FakeMessage> = {}): FakeMessage {
  return receivedMessage({
    messageId: 'message-sent',
    view: 'sent',
    title: 'Docking codes',
    body: 'The codes change at noon.',
    senderAddress: '',
    senderInboxName: '',
    recipientAddresses: ['#zed@public'],
    isRead: true,
    ...values,
  });
}

export const pageSize = 20;
const maximumTitleLength = 128;
const maximumRecipients = 200;
const maximumAttachments = 5;
const addressPattern = /^#[^\s#@]+@[^\s#@]+$/;

interface KnownRequest {
  readonly content: string;
  readonly result: FakeMessage | null;
}

type Values = Readonly<Record<string, unknown>>;

const draftFields = [
  'addresses',
  'toReplySender',
  'title',
  'body',
  'replyToMessageId',
  'contacts',
  'attachmentFileIds',
];

const sendFields = [...draftFields, 'requestId', 'encryptionRequestId', 'attachmentLevels'];

/** Names the whole inbox in an encryption request. */
const inboxItemId = 'inbox';

/**
 * The server's mailbox of the signed-in character, kept in memory, with the client request id rules of the real one.
 * It reads picked contacts from `contacts` and attached files from `storage`, and saves copies there.
 */
export class FakeMailbox {
  private stored: readonly FakeMessage[];
  private readonly requests = new Map<string, KnownRequest>();
  private readonly interruptions = new Map<string, Interruption[]>();
  private readonly held = new HeldAnswers();
  private sent = 0;
  private level: number;
  private levelVersion = 1;

  constructor(
    messages: readonly FakeMessage[] = [],
    private readonly parts: {
      readonly contacts?: FakeContacts;
      readonly storage?: FakeStorage;
      readonly encryption?: FakeEncryption;
      /** The level of the inbox itself; not protected when left out. */
      readonly protectionLevel?: number;
    } = {},
  ) {
    this.stored = messages;
    this.level = parts.protectionLevel ?? 0;
    parts.encryption?.compareWith((itemId, level) => this.compare(itemId, level));
    parts.contacts?.readSendersFrom((messageId) => this.senderOf(messageId));
  }

  get messages(): readonly FakeMessage[] {
    return this.stored;
  }

  get protectionLevel(): number {
    return this.level;
  }

  /** A game master, or the player themselves, gives the inbox a level. */
  setLevel(level: number): void {
    this.level = level;
    this.levelVersion += 1;
  }

  private compare(itemId: string, level: number) {
    return itemId === inboxItemId
      ? { itemVersion: this.levelVersion, levelBefore: this.level, levelAfter: level }
      : null;
  }

  private encryptInbox(values: Values): FakeMessage | Response {
    const { encryption } = this.parts;
    const level = encryption?.approvedLevel(values.encryptionRequestId, inboxItemId) ?? null;
    if (level === null) {
      return errorResponse(409, 'errors.encryptionProofInvalid');
    }
    if (!isAsShown(this.compare(inboxItemId, level), values)) {
      return errorResponse(409, 'errors.encryptionLevelsChanged');
    }
    encryption?.use(values.encryptionRequestId);
    this.setLevel(level);
    return receivedMessage({ messageId: inboxItemId });
  }

  /** A message is as protected as the higher of its own level and that of the inbox it is read in. */
  private levelOf({ encryptionLevel = 0 }: FakeMessage): number {
    return Math.max(encryptionLevel, this.level);
  }

  private lessProtectedCopy(message: FakeMessage) {
    const levelBefore = this.levelOf(message);
    const levelAfter = this.parts.storage?.protectionLevel ?? 0;
    return levelBefore > levelAfter ? { lessProtectedCopy: { levelBefore, levelAfter } } : {};
  }

  /** A message arrives in the inbox, as one sent by another character. */
  deliver(message: FakeMessage): void {
    this.stored = [...this.stored, message];
  }

  /**
   * Interrupts the next request with this method and route after the mailbox address, such as `POST /sent`,
   * `GET /inbox`, `GET /inbox/:id`, `POST /inbox/:id/hidden`, `POST /inbox/:id/saved-copies` or
   * `POST /closed-requests`; `GET` is the mailbox itself.
   */
  interrupt(request: string, interruption: Interruption): this {
    this.interruptions.set(request, [...(this.interruptions.get(request) ?? []), interruption]);
    return this;
  }

  /**
   * Carries out the next request with this method and route at once, as `interrupt` names them, but holds its answer
   * until the returned function is called.
   */
  holdAnswer(request: string): () => void {
    return this.held.hold(request);
  }

  senderOf(messageId: string): FakeSender | null {
    const message = this.find('inbox', messageId);
    return message === undefined
      ? null
      : { address: message.senderAddress, inboxName: message.senderInboxName };
  }

  /** @throws a `TypeError`, as `fetch` does, when the request or its answer is lost. */
  answer(method: string, url: URL, body: unknown): Response | Promise<Response> {
    const route = url.pathname.slice(mailboxPath.length);
    const request = `${method} ${route
      .replace(/^\/(inbox|sent)\/(?!encryption)[^/]+/, '/$1/:id')
      .replace(/\/attachments\/[^/]+/, '')}`.trim();
    const interruption = this.interruptions.get(request)?.shift();
    if (interruption === 'requestLost') {
      throw new TypeError('Failed to fetch');
    }
    if (typeof interruption === 'object') {
      return this.held.answer(
        request,
        errorResponse(interruption.status, interruption.code, interruption.errors),
      );
    }

    const response = this.carryOut(method, route, url, (body ?? {}) as Values);
    if (interruption === 'answerLost') {
      throw new TypeError('Failed to fetch');
    }
    return this.held.answer(request, response);
  }

  private carryOut(method: string, route: string, url: URL, values: Values): Response {
    switch (`${method} ${route}`) {
      case 'GET ':
        return sirenResponse(this.mailboxResource());
      case 'GET /inbox':
      case 'GET /sent':
        return sirenResponse(
          this.pageResource(
            route === '/inbox' ? 'inbox' : 'sent',
            Number(url.searchParams.get('page') ?? 1),
          ),
        );
      case 'POST /sent':
        return Object.keys(values).every((field) => sendFields.includes(field))
          ? this.once('send', values, '', () => this.send(values))
          : errorResponse(400, 'errors.validation');
      case 'POST /encryption-requests': {
        const checked = Object.keys(values).every((field) => draftFields.includes(field))
          ? this.check(values)
          : errorResponse(400, 'errors.validation');
        return checked instanceof Response
          ? checked
          : (this.parts.encryption?.create('message', '') ?? errorResponse(404, 'errors.notFound'));
      }
      case 'POST /inbox/encryption-requests':
        return (
          this.parts.encryption?.create('inbox', inboxItemId) ??
          errorResponse(404, 'errors.notFound')
        );
      case 'POST /inbox/encryption':
        return this.once('encryptInbox', values, '', () => this.encryptInbox(values));
      case 'POST /closed-requests':
        return this.close(values);
    }

    const [, view = '', messageId = '', rest = ''] =
      /^\/(inbox|sent)\/([^/]+)(\/.*)?$/.exec(route) ?? [];
    const message = view === '' ? undefined : this.find(view as FakeMessage['view'], messageId);
    if (message === undefined) {
      return errorResponse(404, 'errors.notFound');
    }
    switch (`${method} ${rest}`) {
      case 'GET ':
        return sirenResponse(messageResource(message, this.lessProtectedCopy(message)));
      case 'POST /read':
        if (view !== 'inbox') {
          return errorResponse(404, 'errors.notFound');
        }
        this.replace(message, { isRead: true });
        return sirenResponse(this.mailboxResource());
      case 'POST /hidden':
        return this.once('hide', values, `${view}/${messageId}`, () => {
          this.replace(message, { hidden: true });
          return message;
        });
      case 'POST /saved-copies':
        return this.saveCopy(values, `${view}/${messageId}`, message, this.levelOf(message));
    }
    const attachment = message.attachments.find(
      ({ attachmentId }) => rest === `/attachments/${attachmentId}/saved-copies`,
    );
    return method === 'POST' && attachment !== undefined
      ? this.saveCopy(values, `${view}/${messageId}${rest}`, attachment, this.levelOf(message))
      : errorResponse(404, 'errors.notFound');
  }

  private saveCopy(
    values: Values,
    source: string,
    { title, body }: { readonly title: string; readonly body: string },
    level: number,
  ): Response {
    return this.parts.storage === undefined
      ? errorResponse(404, 'errors.notFound')
      : this.parts.storage.saveCopy(values, source, title, body, level);
  }

  private once(
    kind: string,
    values: Values,
    subject: string,
    change: () => FakeMessage | Response,
  ): Response {
    const key = `${kind} ${text(values.requestId)}`;
    const content = JSON.stringify([subject, values]);
    const known = this.requests.get(key);
    if (known !== undefined) {
      if (known.result === null) {
        return errorResponse(409, 'errors.requestCancelled');
      }
      return known.content === content
        ? this.result(kind, known.result)
        : errorResponse(409, 'errors.requestIdInUse');
    }

    const result = change();
    if (result instanceof Response) {
      return result;
    }
    this.requests.set(key, { content, result });
    return this.result(kind, result);
  }

  private result(kind: string, message: FakeMessage): Response {
    return kind === 'send'
      ? sirenResponse(
          {
            class: ['sent-message'],
            properties: { messageId: message.messageId, sentAtUtc: message.sentAtUtc },
            links: [{ rel: ['item'], href: messageHref(message) }],
          },
          201,
        )
      : sirenResponse({ ...this.mailboxResource(), class: ['mailbox', 'marked'] });
  }

  private send(values: Values): FakeMessage | Response {
    const checked = this.check(values);
    if (checked instanceof Response) {
      return checked;
    }
    const isEncrypted = values.encryptionRequestId !== undefined;
    const level = isEncrypted
      ? (this.parts.encryption?.approvedLevel(values.encryptionRequestId, '') ?? null)
      : 0;
    if (level === null) {
      return errorResponse(409, 'errors.encryptionProofInvalid');
    }
    const changed = this.filesAboveShown(values, level);
    if (changed.length > 0) {
      return errorResponse(409, 'errors.attachmentLevelsChanged', { fileIds: changed });
    }
    this.parts.encryption?.use(values.encryptionRequestId);
    this.sent += 1;
    const message = sentMessage({
      messageId: `message-sent-${this.sent}`,
      title: text(values.title),
      body: text(values.body),
      sentAtUtc: new Date(Date.UTC(2026, 11, 23, 12, this.sent)).toISOString(),
      encryptionLevel: level,
      ...checked,
    });
    this.stored = [...this.stored, message];
    return message;
  }

  /** The attached files that are more protected now than both the message and the draft show. */
  private filesAboveShown(values: Values, level: number): readonly string[] {
    const shown = list(values.attachmentLevels) as readonly Values[];
    return list(values.attachmentFileIds)
      .map(text)
      .filter((fileId) => {
        const file = this.parts.storage?.items.find(({ itemId }) => itemId === fileId);
        const now = file === undefined ? 0 : this.parts.storage!.levelWithinStorage(file);
        const seen = shown.find((entry) => entry.fileId === fileId)?.level;
        return now > level && now > (typeof seen === 'number' ? seen : 0);
      });
  }

  /** Checks the draft as the server does, and refuses the whole send for anything it cannot resolve. */
  private check(
    values: Values,
  ): Pick<FakeMessage, 'recipientAddresses' | 'attachments'> | Response {
    const title = text(values.title);
    if (title.trim() === '' || title.length > maximumTitleLength) {
      return errorResponse(400, 'errors.invalidMessageTitle');
    }
    if (text(values.body).trim() === '') {
      return errorResponse(400, 'errors.invalidMessageBody');
    }
    const addresses = list(values.addresses).map(text);
    const invalid = addresses.filter((address) => !addressPattern.test(address));
    if (invalid.length > 0) {
      return errorResponse(400, 'errors.invalidAddresses', { addresses: invalid });
    }
    const replyTo =
      typeof values.replyToMessageId === 'string'
        ? this.find('inbox', values.replyToMessageId)
        : undefined;
    if (values.replyToMessageId !== undefined && replyTo === undefined) {
      return errorResponse(400, 'errors.unknownReplySource');
    }
    const contacts = this.pickedContacts(values);
    if (contacts instanceof Response) {
      return contacts;
    }
    const attachments = this.attachedFiles(values);
    if (attachments instanceof Response) {
      return attachments;
    }
    const recipients = [
      ...new Set([
        ...addresses,
        ...contacts,
        ...(values.toReplySender === true && replyTo !== undefined ? [replyTo.senderAddress] : []),
      ]),
    ];
    if (recipients.length === 0) {
      return errorResponse(400, 'errors.noRecipients');
    }
    if (recipients.length > maximumRecipients) {
      return errorResponse(400, 'errors.tooManyRecipients');
    }
    return { recipientAddresses: recipients, attachments };
  }

  /** A picked contact goes to its inbox only while it shows the link version the draft showed. */
  private pickedContacts(values: Values): readonly string[] | Response {
    const picked = list(values.contacts) as readonly Values[];
    const stored = this.parts.contacts?.contacts ?? [];
    const found = picked.map((pick) =>
      stored.find(
        (contact) =>
          contact.contactId === pick.contactId &&
          contact.linkVersion !== undefined &&
          contact.linkVersion === pick.linkVersion,
      ),
    );
    const missing = picked.filter((_pick, index) => found[index] === undefined);
    return missing.length > 0
      ? errorResponse(409, 'errors.contactNotFound', {
          contactIds: missing.map((pick) => text(pick.contactId)),
        })
      : found.map((contact) => contact!.address);
  }

  /** Each attached file is copied as it is when the message is sent. */
  private attachedFiles(values: Values): readonly FakeAttachment[] | Response {
    const fileIds = list(values.attachmentFileIds).map(text);
    if (fileIds.length > maximumAttachments) {
      return errorResponse(400, 'errors.validation');
    }
    const files = fileIds.map((fileId) =>
      this.parts.storage?.items.find((item) => item.kind === 'file' && item.itemId === fileId),
    );
    const missing = fileIds.filter((_fileId, index) => files[index] === undefined);
    return missing.length > 0
      ? errorResponse(409, 'errors.attachmentNotFound', { fileIds: missing })
      : files.map((file, index) => ({
          attachmentId: `attachment-${this.sent + 1}-${index + 1}`,
          title: file!.name,
          body: file!.body,
        }));
  }

  private close(values: Values): Response {
    const key = `${text(values.action)} ${text(values.requestId)}`;
    const result = this.requests.get(key)?.result ?? null;
    if (result === null) {
      this.requests.set(key, { content: '', result: null });
    }
    return sirenResponse({
      class: ['closed-request'],
      properties: {
        succeeded: result !== null,
        ...(result === null || values.action !== 'send'
          ? {}
          : { messageId: result.messageId, sentAtUtc: result.sentAtUtc }),
      },
      links: [{ rel: [mailboxRelation], href: mailboxPath }],
    });
  }

  private find(view: FakeMessage['view'], messageId: string): FakeMessage | undefined {
    return this.stored.find(
      (message) => message.view === view && message.messageId === messageId && !message.hidden,
    );
  }

  private replace(message: FakeMessage, values: Partial<FakeMessage>): void {
    this.stored = this.stored.map((other) =>
      other === message ? { ...message, ...values } : other,
    );
  }

  private shown(view: FakeMessage['view']): readonly FakeMessage[] {
    return this.stored
      .filter((message) => message.view === view && !message.hidden)
      .sort((one, other) => other.sentAtUtc.localeCompare(one.sentAtUtc));
  }

  private mailboxResource() {
    return {
      class: ['mailbox'],
      properties: {
        unreadCount: this.shown('inbox').filter((message) => !message.isRead).length,
        protectionLevel: this.level,
        pageSize,
        maximumTitleLength,
        maximumBodyLength: 10000,
        maximumRecipients,
        maximumAttachments,
      },
      links: [
        { rel: ['self'], href: mailboxPath },
        { rel: [mailboxInboxRelation], href: `${mailboxPath}/inbox` },
        { rel: [mailboxSentRelation], href: `${mailboxPath}/sent` },
        { rel: [characterSessionRelation], href: sessionPath },
        { rel: [liveUpdatesRelation], href: livePath },
      ],
      actions: [
        sendAction('send-message'),
        action('request-message-encryption', `${mailboxPath}/encryption-requests`),
        action('request-inbox-encryption', `${mailboxPath}/inbox/encryption-requests`),
        action('encrypt-inbox', `${mailboxPath}/inbox/encryption`),
        action('close-request', `${mailboxPath}/closed-requests`),
      ],
    };
  }

  /** A page past the end answers with the last page, under its own number, as the server does. */
  private pageResource(view: FakeMessage['view'], asked: number) {
    const messages = this.shown(view);
    const pageCount = Math.max(1, Math.ceil(messages.length / pageSize));
    const pageNumber = Math.min(Math.max(1, asked), pageCount);
    const href = (page: number) => `${mailboxPath}/${view}?page=${page}`;
    return {
      class: [view, 'collection'],
      properties: { pageNumber, pageCount, totalCount: messages.length },
      entities: messages
        .slice((pageNumber - 1) * pageSize, pageNumber * pageSize)
        .map((message) => ({
          rel: ['item'],
          class: [view === 'inbox' ? 'received-message' : 'sent-message'],
          href: messageHref(message),
          properties:
            view === 'inbox'
              ? {
                  messageId: message.messageId,
                  title: message.title,
                  senderAddress: message.senderAddress,
                  sentAtUtc: message.sentAtUtc,
                  encryptionLevel: message.encryptionLevel ?? 0,
                  isRead: message.isRead,
                }
              : {
                  messageId: message.messageId,
                  title: message.title,
                  recipientAddresses: message.recipientAddresses,
                  sentAtUtc: message.sentAtUtc,
                  encryptionLevel: message.encryptionLevel ?? 0,
                },
        })),
      links: [
        { rel: ['self'], href: href(pageNumber) },
        ...(pageNumber > 1 ? [{ rel: ['prev'], href: href(pageNumber - 1) }] : []),
        ...(pageNumber < pageCount ? [{ rel: ['next'], href: href(pageNumber + 1) }] : []),
        { rel: [mailboxRelation], href: mailboxPath },
      ],
    };
  }
}

function text(value: unknown): string {
  return typeof value === 'string' ? value : '';
}

function list(value: unknown): readonly unknown[] {
  return Array.isArray(value) ? value : [];
}

function messageHref({ view, messageId }: Pick<FakeMessage, 'view' | 'messageId'>): string {
  return `${mailboxPath}/${view}/${messageId}`;
}

function action(name: string, href: string) {
  return { name, title: name, href, method: 'POST', type: 'application/json' };
}

function sendAction(name: string) {
  return action(name, `${mailboxPath}/sent`);
}

function messageResource(message: FakeMessage, warning: object) {
  const href = messageHref(message);
  const common = {
    messageId: message.messageId,
    title: message.title,
    sentAtUtc: message.sentAtUtc,
    bodyBlocks: fakeBlocks(message.body),
    replyToMessageId: null,
    encryptionLevel: message.encryptionLevel ?? 0,
    ...warning,
  };
  return {
    class: [message.view === 'inbox' ? 'received-message' : 'sent-message'],
    properties:
      message.view === 'inbox'
        ? {
            ...common,
            senderAddress: message.senderAddress,
            senderInboxName: message.senderInboxName,
            isRead: message.isRead,
          }
        : { ...common, recipientAddresses: message.recipientAddresses },
    entities: message.attachments.map((attachment) => ({
      rel: ['urn:scifilarnetwork:rels:mailbox-attachment'],
      class: ['attachment'],
      properties: {
        attachmentId: attachment.attachmentId,
        title: attachment.title,
        bodyBlocks: fakeBlocks(attachment.body),
      },
      actions: [
        action('save-to-storage', `${href}/attachments/${attachment.attachmentId}/saved-copies`),
      ],
    })),
    links: [{ rel: ['self'], href }],
    actions: [
      ...(message.view === 'inbox'
        ? [action('mark-read', `${href}/read`), sendAction('reply')]
        : []),
      action('hide-message', `${href}/hidden`),
      ...(message.view === 'inbox'
        ? [action('add-to-contacts', `${contactsPath}/from-messages`)]
        : []),
      action('save-to-storage', `${href}/saved-copies`),
    ],
  };
}
