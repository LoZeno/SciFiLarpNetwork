import type { ClientRequests, RecordCommand } from '../api/clientRequests';
import type { SirenAction } from '../api/siren';
import { sendValues, type MessageDraft } from './messageDraft';

export type SendOutcome = 'sent' | 'alreadySent';

/**
 * Sends the draft as it is now. After a send whose answer was lost, it always closes that request first, whether or
 * not the draft changed since: when the first message had not arrived, its id is cancelled and the draft goes out
 * with a new one; when it had been sent, nothing goes out and the player is asked (WEBFORM-33). When closing gets no
 * answer either, nothing is sent and this throws, so the player can try again.
 * @param isConfirmed The player chose to send this one too, after being told that the first one was sent.
 */
export async function sendDraft(
  requests: ClientRequests,
  draft: MessageDraft,
  isConfirmed: boolean,
): Promise<SendOutcome> {
  const command = sendCommand(draft);
  if (!isConfirmed && (await requests.settle(command, { evenIfSame: true })) !== null) {
    return 'alreadySent';
  }
  await requests.send(command);
  return 'sent';
}

/** Hides a message from this inbox's view. A lost hide is closed by the next one, and never sent again unasked. */
export async function hideMessage(requests: ClientRequests, action: SirenAction): Promise<void> {
  await settleThenSend(requests, { kind: 'hide', subject: action.href, action, values: {} });
}

/** **Save to Storage** of a message or an attachment, settled through the Storage's own close action. */
export async function saveCopy(requests: ClientRequests, action: SirenAction): Promise<void> {
  await settleThenSend(requests, { kind: 'copy', subject: action.href, action, values: {} });
}

/** **Add to contacts**: the server takes the sender's inbox from the message, so no address is sent. */
export async function addSender(
  requests: ClientRequests,
  action: SirenAction,
  messageId: string,
  name: string,
  notes: string,
): Promise<void> {
  await settleThenSend(requests, {
    kind: 'addFromMessage',
    subject: messageId,
    action,
    values: { messageId, name, notes },
  });
}

/** Links a contact added by hand to the sender of the message, keeping its name and notes. */
export async function linkSender(
  requests: ClientRequests,
  action: SirenAction,
  version: number,
  messageId: string,
): Promise<void> {
  await settleThenSend(requests, {
    kind: 'link',
    subject: action.href,
    action,
    values: { version, messageId },
  });
}

function sendCommand(draft: MessageDraft): RecordCommand {
  return { kind: 'send', subject: 'draft', action: draft.send, values: sendValues(draft) };
}

async function settleThenSend(requests: ClientRequests, command: RecordCommand): Promise<void> {
  await requests.settle(command);
  await requests.send(command);
}
