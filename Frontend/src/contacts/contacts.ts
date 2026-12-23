import { ApiError, type ApiClient } from '../api/client';
import type { SirenAction, SirenEntity } from '../api/siren';
import { readContentBlocks, type ContentBlock } from '../content/contentBlocks';
import { findAction } from '../networks/characterSession';

export const noInboxCode = 'errors.noSenderInbox';
export const changedOnAnotherDeviceCode = 'errors.changedOnAnotherDevice';

export interface ContactSummary {
  readonly contactId: string;
  readonly href: string;
  readonly name: string;
  readonly address: string;
  /** The notes as plain text. */
  readonly notesText: string;
  readonly notesFirstLine: string;
  /** Changes only when the contact is linked to an inbox or loses its link; `null` for a contact added by hand. */
  readonly linkVersion: number | null;
}

export interface ContactList {
  readonly contacts: readonly ContactSummary[];
  readonly add: SirenAction;
  readonly preview: SirenAction;
  readonly close: SirenAction;
}

export interface Contact {
  readonly contactId: string;
  readonly version: number;
  readonly name: string;
  readonly address: string;
  /** The notes as typed. */
  readonly notes: string;
  readonly notesBlocks: readonly ContentBlock[];
  readonly edit: SirenAction;
  readonly remove: SirenAction;
  /** Links a contact added by hand to the sender of a received message; `null` for one that follows an inbox. */
  readonly link: SirenAction | null;
}

/** What the player typed in the contact form. */
export interface ContactDraft {
  readonly name: string;
  readonly address: string;
  readonly notes: string;
}

export const emptyDraft: ContactDraft = { name: '', address: '', notes: '' };

export async function loadContacts(client: ApiClient, href: string): Promise<ContactList> {
  const entity = await client.getResource(href);
  return {
    contacts: (entity.entities ?? []).flatMap(readSummary),
    add: requiredAction(entity, 'add-contact'),
    preview: requiredAction(entity, 'preview-notes'),
    close: requiredAction(entity, 'close-request'),
  };
}

export async function loadContact(client: ApiClient, href: string): Promise<Contact> {
  const entity = await client.getResource(href);
  const { name, address, notes, notesBlocks } = entity.properties ?? {};
  return {
    ...readSaved(entity),
    name: requiredText(name),
    address: requiredText(address),
    notes: requiredText(notes),
    notesBlocks: readContentBlocks(notesBlocks),
    edit: requiredAction(entity, 'edit-contact'),
    remove: requiredAction(entity, 'remove-contact'),
    link: findAction(entity, 'link-contact'),
  };
}

export async function previewNotes(
  client: ApiClient,
  action: SirenAction,
  text: string,
): Promise<readonly ContentBlock[]> {
  const entity = await client.submitAction(action, { text }, { mayGiveUp: true });
  return readContentBlocks(entity?.properties?.blocks);
}

/** Closes an unanswered contact request; returns what it had done, or `null` when it did nothing. */
export async function closeContactRequest(
  client: ApiClient,
  action: SirenAction,
  kind: string,
  requestId: string,
): Promise<SirenEntity | null> {
  const entity = await client.submitAction(
    action,
    { requestId, action: kind },
    { mayGiveUp: true },
  );
  if (entity === null || typeof entity.properties?.succeeded !== 'boolean') {
    throw unreadable();
  }
  return entity.properties.succeeded ? entity : null;
}

/** The contact an answer is about, and its version after the change. */
export function readSaved(entity: SirenEntity): {
  readonly contactId: string;
  readonly version: number;
} {
  const { contactId, version } = entity.properties ?? {};
  if (typeof contactId !== 'string' || typeof version !== 'number') {
    throw unreadable();
  }
  return { contactId, version };
}

export function requiredAction(entity: SirenEntity, name: string): SirenAction {
  const action = findAction(entity, name);
  if (action === null) {
    throw unreadable();
  }
  return action;
}

/** The contacts whose name, address or notes contain `search`, in the order given. */
export function searchContacts(
  contacts: readonly ContactSummary[],
  search: string,
  locale: string,
): readonly ContactSummary[] {
  const wanted = search.trim().toLocaleLowerCase(locale);
  return contacts.filter(({ name, address, notesText }) =>
    [name, address, notesText].some((text) => text.toLocaleLowerCase(locale).includes(wanted)),
  );
}

/**
 * The address field's value after the player typed or pasted: the `#` every address starts with is added when it is
 * missing and never doubled (SPEC-49).
 */
export function typedAddress(typed: string): string {
  const address = typed.trimStart().replace(/^#+/, '#');
  return address !== '' && !address.startsWith('#') ? `#${address}` : address;
}

function readSummary(entity: SirenEntity): readonly ContactSummary[] {
  const { contactId, name, address, notesText, notesFirstLine, linkVersion } =
    entity.properties ?? {};
  return typeof contactId === 'string' &&
    typeof name === 'string' &&
    typeof address === 'string' &&
    entity.href !== undefined
    ? [
        {
          contactId,
          href: entity.href,
          name,
          address,
          notesText: typeof notesText === 'string' ? notesText : '',
          notesFirstLine: typeof notesFirstLine === 'string' ? notesFirstLine : '',
          linkVersion: typeof linkVersion === 'number' ? linkVersion : null,
        },
      ]
    : [];
}

function requiredText(value: unknown): string {
  if (typeof value !== 'string') {
    throw unreadable();
  }
  return value;
}

function unreadable(): ApiError {
  return new ApiError(500, 'errors.requestFailed');
}
