import type { ClientRequests, RecordCommand, SettledCommand } from '../api/clientRequests';
import { ApiError } from '../api/client';
import type { SirenAction } from '../api/siren';
import { linkHref } from '../device/deviceApi';
import { readSaved, requiredAction, type Contact, type ContactDraft } from './contacts';

/** The contact a form or a removal is about, as far as this client knows what the server holds. */
export type ContactTarget =
  | {
      readonly state: 'new';
      /** Tells this new contact from another one typed later. */
      readonly subject: string;
      readonly add: SirenAction;
    }
  | {
      readonly state: 'existing';
      readonly subject: string;
      readonly contactId: string;
      readonly version: number;
      /** The address the player has not changed; only another one is sent. */
      readonly address: string;
      readonly edit: SirenAction;
      readonly remove: SirenAction;
    };

export type ExistingContact = Extract<ContactTarget, { state: 'existing' }>;

export interface SavedContact {
  readonly href: string;
}

/** The player's own earlier removal turned out to have worked, so there is nothing left to change. */
export const alreadyRemoved = 'removed';

export function targetOf(contact: Contact): ExistingContact {
  return {
    state: 'existing',
    subject: contact.contactId,
    contactId: contact.contactId,
    version: contact.version,
    address: contact.address,
    edit: contact.edit,
    remove: contact.remove,
  };
}

/**
 * Saves the typed contact. When an earlier request's answer was lost, it first learns what that request did, so a
 * contact is never added twice and the player's own change never makes this one stale.
 * @param onSettled Receives what the server holds now, to be used when saving has to be tried again.
 * @returns the saved contact's address in the API, or `alreadyRemoved`.
 */
export async function saveContact(
  requests: ClientRequests,
  target: ContactTarget,
  draft: ContactDraft,
  onSettled: (target: ContactTarget) => void,
): Promise<SavedContact | typeof alreadyRemoved> {
  const settled = await requests.settle(saveCommand(target, draft));
  const current = settled === null ? target : afterSettled(target, settled);
  if (current === alreadyRemoved) {
    return alreadyRemoved;
  }

  onSettled(current);
  const href = linkHref(await requests.send(saveCommand(current, draft)), 'item');
  if (href === null) {
    throw new ApiError(500, 'errors.requestFailed');
  }
  return { href };
}

export async function removeContact(
  requests: ClientRequests,
  target: ExistingContact,
  onSettled: (target: ExistingContact) => void,
): Promise<void> {
  const settled = await requests.settle(removeCommand(target));
  const current = settled === null ? target : afterSettled(target, settled);
  if (current === alreadyRemoved || current.state === 'new') {
    return;
  }

  onSettled(current);
  await requests.send(removeCommand(current));
}

function saveCommand(target: ContactTarget, { name, address, notes }: ContactDraft): RecordCommand {
  return target.state === 'new'
    ? {
        kind: 'add',
        subject: target.subject,
        action: target.add,
        values: { name, address, notes },
      }
    : {
        kind: 'edit',
        subject: target.subject,
        action: target.edit,
        values: {
          version: target.version,
          name,
          ...(address === target.address ? {} : { address }),
          notes,
        },
      };
}

function removeCommand(target: ExistingContact): RecordCommand {
  return {
    kind: 'remove',
    subject: target.subject,
    action: target.remove,
    values: { version: target.version },
  };
}

function sentAddress({ values: { address } }: RecordCommand): string | null {
  return typeof address === 'string' ? address : null;
}

/** What `target` became through the player's own earlier request, when that request was about the same contact. */
function afterSettled(
  target: ContactTarget,
  { command, result }: SettledCommand,
): ContactTarget | typeof alreadyRemoved {
  const { contactId, version } = readSaved(result);
  const isSameContact =
    command.subject === target.subject ||
    (target.state === 'existing' && target.contactId === contactId);
  if (!isSameContact) {
    return target;
  }

  if (command.kind === 'remove') {
    return alreadyRemoved;
  }

  const known = target.state === 'existing' ? target : { version: 0, address: '' };
  return {
    state: 'existing',
    subject: target.subject,
    contactId,
    version: Math.max(version, known.version),
    address: version > known.version ? (sentAddress(command) ?? known.address) : known.address,
    edit: requiredAction(result, 'edit-contact'),
    remove: requiredAction(result, 'remove-contact'),
  };
}
