import {
  breachInboxRelation,
  breachRelation,
  breachSentRelation,
  mediaContentRelation,
} from '../../src/api/siren';
import type { MailboxView } from '../../src/mailbox/mailbox';
import { fakeBody } from './fakeStorage';
import { breachPath, errorResponse, sirenResponse } from './sirenResources';

const mediaContentPath = '/api/v1/device/media/{mediaId}/content';
const pageSize = 20;

export interface FakeBreachMessage {
  /** The message in its view of its inbox. */
  readonly placeId: string;
  /** The Inbox view when absent. */
  readonly view?: MailboxView;
  readonly title: string;
  readonly body: string;
  /** The sender of a received message, or the recipients of a sent one. */
  readonly addresses: readonly string[];
  readonly sentAtUtc?: string;
  /** The owner of the inbox hid it from the view. */
  readonly isHidden?: boolean;
  /** Its own level; 0 when absent. */
  readonly level?: number;
  readonly attachments?: readonly {
    readonly attachmentId: string;
    readonly title: string;
    readonly body: string;
  }[];
}

/**
 * The messages of one open inbox of the fake breached network, newest first. A hidden one is a level harder than the
 * inbox and its own encryption (WEBFORM-12).
 */
export class FakeBreachMessages {
  private readonly hackedIds = new Set<string>();
  private readonly decodedIds = new Set<string>();

  constructor(
    private readonly inboxHref: string,
    private readonly inboxLevel: number,
    private readonly messages: readonly FakeBreachMessage[],
    private readonly showsLevels: boolean,
  ) {}

  get viewLinks() {
    return [
      { rel: [breachInboxRelation], href: this.viewHref('inbox') },
      { rel: [breachSentRelation], href: this.viewHref('sent') },
    ];
  }

  /** A challenge on a message was won. */
  hack(placeId: string): void {
    this.hackedIds.add(placeId);
  }

  isReadable(placeId: string, attachmentId?: string): boolean {
    const message = this.find(placeId);
    return (
      message !== undefined &&
      !this.isLocked(message) &&
      (attachmentId === undefined ||
        (message.attachments ?? []).some((attached) => attached.attachmentId === attachmentId))
    );
  }

  /** Answers a page past the end with the last one, as the server does. */
  list(view: MailboxView, page: number): Response {
    const found = this.messages.filter((message) => (message.view ?? 'inbox') === view);
    const pageCount = Math.max(1, Math.ceil(found.length / pageSize));
    const pageNumber = Math.min(Math.max(1, page), pageCount);
    const hrefTo = (target: number) => `${this.viewHref(view)}?page=${target}`;
    return sirenResponse({
      class: ['breach-messages', view, 'collection'],
      properties: { pageNumber, pageCount, totalCount: found.length },
      entities: found.slice((pageNumber - 1) * pageSize, pageNumber * pageSize).map((message) => {
        const isLocked = this.isLocked(message);
        return {
          rel: ['item'],
          class: ['breach-message'],
          properties: {
            ...originOf(message),
            isLocked,
            ...(isLocked ? {} : { title: message.title }),
            ...(isLocked && this.showsLevels ? { level: this.levelOf(message) } : {}),
          },
        };
      }),
      links: [
        { rel: ['self'], href: hrefTo(pageNumber) },
        ...(pageNumber > 1 ? [{ rel: ['prev'], href: hrefTo(pageNumber - 1) }] : []),
        ...(pageNumber < pageCount ? [{ rel: ['next'], href: hrefTo(pageNumber + 1) }] : []),
        ...this.viewLinks,
        { rel: [breachRelation], href: breachPath },
      ],
    });
  }

  /** @param request What is asked of the message, such as `open`. */
  answerMessage(placeId: string, request: string): Response {
    const message = this.find(placeId);
    if (message === undefined) {
      return errorResponse(404, 'errors.breachMessageGone');
    }
    if (this.isLocked(message)) {
      return errorResponse(403, 'errors.breachMessageLocked');
    }
    if (request === 'decoding') {
      this.decodedIds.add(placeId);
      return new Response(null, { status: 204 });
    }
    const isDecodingDue = this.levelOf(message) > 0 && !this.decodedIds.has(placeId);
    return sirenResponse({
      class: ['breach-message'],
      properties: {
        ...originOf(message),
        title: message.title,
        bodyBlocks: fakeBody(message.body),
      },
      entities: (message.attachments ?? []).map(({ attachmentId, title, body }) => ({
        rel: ['urn:scifilarnetwork:rels:mailbox-attachment'],
        class: ['attachment'],
        properties: { attachmentId, title, bodyBlocks: fakeBody(body) },
        actions: [post('copy-to-datapad', `${breachPath}/copies`)],
      })),
      links: [
        ...this.viewLinks,
        { rel: [breachRelation], href: breachPath },
        { rel: [mediaContentRelation], href: mediaContentPath },
      ],
      actions: [
        post('copy-to-datapad', `${breachPath}/copies`),
        ...(isDecodingDue
          ? [post('mark-decoded', `${this.inboxHref}/messages/${placeId}/decoding`)]
          : []),
      ],
    });
  }

  private viewHref(view: MailboxView): string {
    return `${this.inboxHref}/messages/${view}`;
  }

  private find(placeId: string): FakeBreachMessage | undefined {
    return this.messages.find((message) => message.placeId === placeId);
  }

  private levelOf({ level = 0, isHidden = false }: FakeBreachMessage): number {
    return Math.max(level, this.inboxLevel) + (isHidden ? 1 : 0);
  }

  private isLocked(message: FakeBreachMessage): boolean {
    return this.levelOf(message) > this.inboxLevel && !this.hackedIds.has(message.placeId);
  }
}

function originOf({ placeId, addresses, sentAtUtc, isHidden = false }: FakeBreachMessage) {
  return { placeId, addresses, sentAtUtc: sentAtUtc ?? '2027-01-01T10:00:00Z', isHidden };
}

function post(name: string, href: string) {
  return { name, href, method: 'POST', type: 'application/json', title: name };
}
