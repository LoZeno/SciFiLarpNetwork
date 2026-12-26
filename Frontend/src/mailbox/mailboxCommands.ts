import type { ClientRequests, RecordCommand, SettledCommand } from '../api/clientRequests';
import type { SirenAction } from '../api/siren';
import { readSaved, requiredAction } from '../contacts/contacts';
import { sendValues, shownLevels, type MessageDraft } from './messageDraft';

export type SendOutcome = 'sent' | 'alreadySent';

/**
 * Sends the draft as it is now. After a send whose answer was lost, it always closes that request first, whether or
 * not the draft changed since: when the first message had not arrived, its id is cancelled and the draft goes out
 * with a new one; when it had been sent, nothing goes out and the player is asked (WEBFORM-33). When closing gets no
 * answer either, nothing is sent and this throws, so the player can try again.
 * @param isConfirmed The player chose to send this one too, after being told that the first one was sent.
 * @param encryptionRequestId The approved request that encrypts the message; `null` to send it without encryption.
 */
export async function sendDraft(
  requests: ClientRequests,
  draft: MessageDraft,
  isConfirmed: boolean,
  encryptionRequestId: string | null,
): Promise<SendOutcome> {
  const command = sendCommand(draft, encryptionRequestId);
  if (!isConfirmed && (await wasSent(requests, draft))) {
    return 'alreadySent';
  }
  await requests.send(command);
  return 'sent';
}

/** Closes an earlier send whose answer was lost, and says whether it had gone out. */
export async function wasSent(requests: ClientRequests, draft: MessageDraft): Promise<boolean> {
  return (await requests.settle(sendCommand(draft, null), { evenIfSame: true })) !== null;
}

/** Hides a message from this inbox's view. A lost hide is closed by the next one, and never sent again unasked. */
export async function hideMessage(requests: ClientRequests, action: SirenAction): Promise<void> {
  const command = { kind: 'hide', subject: action.href, action, values: {} };
  await requests.settle(command);
  await requests.send(command);
}

/**
 * What **Add to contacts** on one message is about, as far as this client knows what the server holds: no contact
 * yet, or the contact an earlier add of this form made, whose answer was lost.
 */
export type SenderTarget =
  | {
      readonly state: 'new';
      readonly add: SirenAction;
      readonly messageId: string;
    }
  | {
      readonly state: 'added';
      readonly messageId: string;
      readonly contactId: string;
      readonly version: number;
      readonly edit: SirenAction;
    };

export type SenderSaved = 'added' | 'linked';

/**
 * **Add to contacts**: the server takes the sender's inbox from the message, so no address is sent. When an earlier
 * add or link of this form turns out to have been saved, a changed name or notes go out as a change of that contact,
 * which keeps it linked, and a link finishes as linked (WEBFORM-34).
 * @param onSettled Receives what the server holds now, to be used when saving has to be tried again.
 */
export async function addSender(
  requests: ClientRequests,
  target: SenderTarget,
  name: string,
  notes: string,
  onSettled: (target: SenderTarget) => void,
): Promise<SenderSaved> {
  const settled = await requests.settle(senderCommand(target, name, notes));
  if (settled !== null && isLinkOf(settled, target.messageId)) {
    return 'linked';
  }
  const current = settled === null ? target : afterSettled(target, settled);
  onSettled(current);
  await requests.send(senderCommand(current, name, notes));
  return 'added';
}

/**
 * Links a contact added by hand to the sender of the message, keeping its name and notes. A lost link is sent again
 * with its request id, so it is never refused for having worked.
 */
export async function linkSender(
  requests: ClientRequests,
  action: SirenAction,
  version: number,
  messageId: string,
): Promise<void> {
  const command: RecordCommand = {
    kind: 'link',
    subject: action.href,
    action,
    values: { version, messageId },
  };
  const settled = await requests.settle(command);
  if (settled !== null && isLinkOf(settled, messageId)) {
    return;
  }
  await requests.send(command);
}

function senderCommand(target: SenderTarget, name: string, notes: string): RecordCommand {
  return target.state === 'new'
    ? {
        kind: 'addFromMessage',
        subject: target.messageId,
        action: target.add,
        values: { messageId: target.messageId, name, notes },
      }
    : {
        kind: 'edit',
        subject: target.contactId,
        action: target.edit,
        values: { version: target.version, name, notes },
      };
}

function isLinkOf({ command }: SettledCommand, messageId: string): boolean {
  return command.kind === 'link' && command.values.messageId === messageId;
}

/** The contact this form's own earlier add or change saved, when the settled request was one of them. */
function afterSettled(target: SenderTarget, { command, result }: SettledCommand): SenderTarget {
  const isOwnAdd = command.kind === 'addFromMessage' && command.subject === target.messageId;
  const isOwnEdit =
    command.kind === 'edit' && target.state === 'added' && command.subject === target.contactId;
  if (!isOwnAdd && !isOwnEdit) {
    return target;
  }
  const { contactId, version } = readSaved(result);
  return {
    state: 'added',
    messageId: target.messageId,
    contactId,
    version: Math.max(version, target.state === 'added' ? target.version : 0),
    edit: requiredAction(result, 'edit-contact'),
  };
}

function sendCommand(draft: MessageDraft, encryptionRequestId: string | null): RecordCommand {
  return {
    kind: 'send',
    subject: 'draft',
    action: draft.send,
    values: {
      ...sendValues(draft),
      ...shownLevels(draft),
      ...(encryptionRequestId === null ? {} : { encryptionRequestId }),
    },
  };
}
