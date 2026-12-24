import type { MessagePage, MessageSummary } from '../mailbox/mailbox';

/** The newest messages of the inbox as last read, newest first. */
export interface InboxTop {
  readonly messages: readonly MessageSummary[];
  /** Whether the inbox holds older messages than these. */
  readonly hasOlder: boolean;
}

/** Whether `message` came in after `baseline` was read, and not from the older messages it left out. */
function isNewSince(baseline: InboxTop, message: MessageSummary): boolean {
  const oldest = baseline.messages.at(-1);
  return (
    baseline.messages.every(({ messageId }) => messageId !== message.messageId) &&
    (!baseline.hasOlder ||
      oldest === undefined ||
      Date.parse(message.sentAtUtc) > Date.parse(oldest.sentAtUtc))
  );
}

/**
 * Reads the newest messages, page by page, until it reaches one that `baseline` already had.
 * @param baseline `null` reads only the first page, to become the baseline.
 */
export async function readInboxTop(
  loadPage: (pageNumber: number) => Promise<MessagePage>,
  baseline: InboxTop | null,
): Promise<InboxTop> {
  const messages: MessageSummary[] = [];
  for (let pageNumber = 1; ; pageNumber += 1) {
    const page = await loadPage(pageNumber);
    messages.push(...page.messages);
    const isAllNew =
      baseline !== null && page.messages.every((message) => isNewSince(baseline, message));
    if (!page.hasNext || !isAllNew) {
      return { messages, hasOlder: page.hasNext };
    }
  }
}

/** The same messages with none unread, as an inbox that was closed has nothing left to notify. */
export function allRead(top: InboxTop): InboxTop {
  return {
    ...top,
    messages: top.messages.map((message) =>
      message.view === 'inbox' ? { ...message, isRead: true } : message,
    ),
  };
}

/** How many messages came in after `baseline` and are still unread and not hidden (SPEC-61). */
export function countNewMessages(baseline: InboxTop, top: InboxTop): number {
  const unread = top.messages.filter(
    (message) => message.view === 'inbox' && !message.isRead && isNewSince(baseline, message),
  );
  return new Set(unread.map(({ messageId }) => messageId)).size;
}
