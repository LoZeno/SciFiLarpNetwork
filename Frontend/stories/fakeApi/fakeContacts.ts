import { contactsRelation } from '../../src/api/siren';
import { HeldAnswers } from './heldAnswers';
import { errorResponse, sessionPath, sirenResponse } from './sirenResources';

export const contactsPath = '/api/v1/device/contacts';

/** Offered on the character session of a character with an open inbox. */
export const contactsFeature = {
  relation: contactsRelation,
  title: 'Contacts',
  href: contactsPath,
};

export interface FakeContact {
  readonly contactId: string;
  readonly name: string;
  readonly address: string;
  readonly notes: string;
  readonly version: number;
  /** Set for a contact that follows an inbox, as one added from a received message does. */
  readonly linkVersion?: number;
}

/** The sender of a received message, as **Add to contacts** takes it from the message. */
export interface FakeSender {
  readonly address: string;
  readonly inboxName: string;
}

/** What happens to one later request instead of a normal answer. */
export type Interruption =
  /** The server carries the request out, but its answer never arrives. */
  | 'answerLost'
  /** The request never reaches the server. */
  | 'requestLost'
  /** The server refuses it with this status and code, and the details of the refusal, such as the missing files. */
  | {
      readonly status: number;
      readonly code: string;
      readonly errors?: Readonly<Record<string, readonly string[]>>;
      readonly retryAfterSeconds?: number;
    };

interface KnownRequest {
  readonly content: string;
  readonly result: { readonly contactId: string; readonly version: number } | null;
}

type Values = Readonly<Record<string, unknown>>;

export function sampleContact(values: Partial<FakeContact> = {}): FakeContact {
  return {
    contactId: 'contact-vex',
    name: 'Vex',
    address: '#vex@public',
    notes: '',
    version: 1,
    ...values,
  };
}

/** The server's contacts, kept in memory, with the client request id rules of the real one. */
export class FakeContacts {
  private stored: readonly FakeContact[];
  private readonly requests = new Map<string, KnownRequest>();
  private readonly interruptions = new Map<string, Interruption[]>();
  private readonly held = new HeldAnswers();
  private added = 0;
  private senderOf: (messageId: string) => FakeSender | null = () => null;

  constructor(contacts: readonly FakeContact[] = []) {
    this.stored = contacts;
  }

  /** Where **Add to contacts** and linking find the sender of a received message. */
  readSendersFrom(senderOf: (messageId: string) => FakeSender | null): this {
    this.senderOf = senderOf;
    return this;
  }

  get contacts(): readonly FakeContact[] {
    return this.stored;
  }

  /** Changes or removes contacts as the same character would on another device. */
  changeElsewhere(change: (contacts: readonly FakeContact[]) => readonly FakeContact[]): void {
    this.stored = change(this.stored);
  }

  /** Interrupts the next request with this method, such as `POST`, and path after the contacts address. */
  interrupt(request: string, interruption: Interruption): this {
    this.interruptions.set(request, [...(this.interruptions.get(request) ?? []), interruption]);
    return this;
  }

  /** @throws a `TypeError`, as `fetch` does, when the request or its answer is lost. */
  answer(method: string, path: string, body: unknown): Response | Promise<Response> {
    const route = path.slice(contactsPath.length);
    const request = `${method} ${/^\/(closed-requests|notes-preview|from-messages)$/.test(route) || route === '' ? route : route.replace(/^\/[^/]+/, '/:id')}`;
    const interruption = this.interruptions.get(request.trim())?.shift();
    if (interruption === 'requestLost') {
      throw new TypeError('Failed to fetch');
    }
    if (typeof interruption === 'object') {
      return errorResponse(interruption.status, interruption.code);
    }

    const response = this.carryOut(method, route, (body ?? {}) as Values);
    if (interruption === 'answerLost') {
      throw new TypeError('Failed to fetch');
    }
    return this.held.answer(request.trim(), response);
  }

  /** Carries out the next request named as `interrupt` names them at once, but holds its answer until released. */
  holdAnswer(request: string): () => void {
    return this.held.hold(request);
  }

  private carryOut(method: string, route: string, values: Values): Response {
    const contactId = route.slice(1);
    switch (`${method} ${route}`) {
      case 'GET ':
        return sirenResponse(listResource(this.stored));
      case 'POST ':
        return this.once('add', values, '', () => this.add(values));
      case 'POST /closed-requests':
        return this.close(values);
      case 'POST /from-messages':
        return this.once('addFromMessage', values, '', () => this.addFromMessage(values));
      case 'POST /notes-preview':
        return sirenResponse({
          class: ['content-preview'],
          properties: { blocks: fakeBlocks(text(values.text)) },
        });
    }
    if (method === 'POST' && contactId.endsWith('/link')) {
      const linked = contactId.slice(0, -'/link'.length);
      return this.once('link', values, linked, () => this.link(linked, values));
    }
    switch (method) {
      case 'GET': {
        const contact = this.stored.find((candidate) => candidate.contactId === contactId);
        return contact === undefined
          ? errorResponse(404, 'errors.notFound')
          : sirenResponse(contactResource(contact));
      }
      case 'PUT':
        return this.once('edit', values, contactId, () => this.edit(contactId, values));
      case 'DELETE':
        return this.once('remove', values, contactId, () => this.remove(contactId, values));
      default:
        return errorResponse(405, 'errors.requestFailed');
    }
  }

  private once(
    kind: string,
    values: Values,
    contactId: string,
    change: () => KnownRequest['result'] | Response,
  ): Response {
    const key = `${kind} ${text(values.requestId)}`;
    const content = JSON.stringify([contactId, values]);
    const known = this.requests.get(key);
    if (known !== undefined) {
      if (known.result === null) {
        return errorResponse(409, 'errors.requestCancelled');
      }
      return known.content === content
        ? sirenResponse(savedResource(known.result))
        : errorResponse(409, 'errors.requestIdInUse');
    }

    const result = change();
    if (result instanceof Response) {
      return result;
    }
    this.requests.set(key, { content, result });
    return sirenResponse(savedResource(result!), kind.startsWith('add') ? 201 : 200);
  }

  /** As the server: a linked contact with the sender is already there; one added by hand can be linked instead. */
  private addFromMessage(values: Values): KnownRequest['result'] | Response {
    const sender = this.senderOf(text(values.messageId));
    if (sender === null) {
      return errorResponse(404, 'errors.notFound');
    }
    if (text(values.name).trim() === '') {
      return errorResponse(400, 'errors.invalidName');
    }
    const existing = this.stored.find((contact) => contact.address === sender.address);
    if (existing !== undefined) {
      return existing.linkVersion === undefined
        ? errorResponse(409, 'errors.contactCanBeLinked', {
            contactIds: [existing.contactId],
            versions: [String(existing.version)],
          })
        : errorResponse(409, 'errors.contactAlreadyExists');
    }
    this.added += 1;
    const contact: FakeContact = {
      contactId: `contact-added-${this.added}`,
      name: text(values.name).trim(),
      address: sender.address,
      notes: text(values.notes),
      version: 1,
      linkVersion: 1,
    };
    this.stored = [...this.stored, contact];
    return contact;
  }

  private link(contactId: string, values: Values): KnownRequest['result'] | Response {
    const contact = this.current(contactId, values);
    if (contact === null) {
      return errorResponse(409, 'errors.changedOnAnotherDevice');
    }
    const sender = this.senderOf(text(values.messageId));
    if (sender === null || sender.address !== contact.address) {
      return errorResponse(404, 'errors.notFound');
    }
    const linked = { ...contact, version: contact.version + 1, linkVersion: 1 };
    this.stored = this.stored.map((other) => (other === contact ? linked : other));
    return linked;
  }

  private add(values: Values): KnownRequest['result'] | Response {
    const refusal = this.refusal(values, null);
    if (refusal !== null) {
      return refusal;
    }
    this.added += 1;
    const contact = {
      contactId: `contact-added-${this.added}`,
      name: text(values.name).trim(),
      address: text(values.address).toLowerCase(),
      notes: text(values.notes),
      version: 1,
    };
    this.stored = [...this.stored, contact];
    return contact;
  }

  private edit(contactId: string, values: Values): KnownRequest['result'] | Response {
    const contact = this.current(contactId, values);
    if (contact === null) {
      return errorResponse(409, 'errors.changedOnAnotherDevice');
    }
    const refusal = this.refusal({ address: contact.address, ...values }, contactId);
    if (refusal !== null) {
      return refusal;
    }
    const { linkVersion, ...unlinked } = contact;
    const edited: FakeContact = {
      ...(typeof values.address === 'string' || linkVersion === undefined
        ? unlinked
        : { ...unlinked, linkVersion }),
      name: text(values.name).trim(),
      address: typeof values.address === 'string' ? values.address.toLowerCase() : contact.address,
      notes: text(values.notes),
      version: contact.version + 1,
    };
    this.stored = this.stored.map((other) => (other === contact ? edited : other));
    return edited;
  }

  private remove(contactId: string, values: Values): KnownRequest['result'] | Response {
    const contact = this.current(contactId, values);
    if (contact === null) {
      return errorResponse(409, 'errors.changedOnAnotherDevice');
    }
    this.stored = this.stored.filter((other) => other !== contact);
    return contact;
  }

  private close(values: Values): Response {
    const kind = text(values.action);
    const key = `${kind} ${text(values.requestId)}`;
    const result = this.requests.get(key)?.result ?? null;
    if (result === null) {
      this.requests.set(key, { content: '', result: null });
    }
    return sirenResponse({
      class: ['closed-request'],
      properties: {
        succeeded: result !== null,
        ...(result === null ? {} : { contactId: result.contactId, version: result.version }),
      },
      links: [{ rel: [contactsRelation], href: contactsPath }],
      actions: result === null || kind === 'remove' ? [] : changeActions(result.contactId),
    });
  }

  private current(contactId: string, values: Values): FakeContact | null {
    return (
      this.stored.find(
        (contact) => contact.contactId === contactId && contact.version === values.version,
      ) ?? null
    );
  }

  private refusal(values: Values, contactId: string | null): Response | null {
    if (text(values.name).trim() === '') {
      return errorResponse(400, 'errors.invalidName');
    }
    if (!/^#[^\s#@]+@[^\s#@]+$/.test(text(values.address))) {
      return errorResponse(400, 'errors.invalidContactAddress');
    }
    return this.stored.some(
      (other) =>
        other.contactId !== contactId && other.address === text(values.address).toLowerCase(),
    )
      ? errorResponse(409, 'errors.contactAlreadyExists')
      : null;
  }
}

function text(value: unknown): string {
  return typeof value === 'string' ? value : '';
}

function contactHref(contactId: string): string {
  return `${contactsPath}/${contactId}`;
}

function action(name: string, title: string, href: string, method: string) {
  return { name, title, href, method, type: 'application/json' };
}

function changeActions(contactId: string) {
  return [
    action('edit-contact', 'Edit contact', contactHref(contactId), 'PUT'),
    action('remove-contact', 'Remove contact', contactHref(contactId), 'DELETE'),
  ];
}

function listResource(contacts: readonly FakeContact[]) {
  return {
    class: ['contacts', 'collection'],
    properties: { maximumNameLength: 64, maximumNotesLength: 2000, maximumContacts: 200 },
    entities: [...contacts]
      .sort((one, other) => one.name.localeCompare(other.name))
      .map(({ contactId, name, address, notes, version, linkVersion }) => ({
        rel: ['item'],
        class: ['contact'],
        href: contactHref(contactId),
        properties: {
          contactId,
          name,
          address,
          version,
          ...(linkVersion === undefined ? {} : { linkVersion }),
          notesText: fakePlainText(notes),
          notesFirstLine: fakePlainText(notes.trimStart().split('\n')[0] ?? ''),
        },
      })),
    links: [{ rel: ['self'], href: contactsPath }],
    actions: [
      action('add-contact', 'Add contact', contactsPath, 'POST'),
      action('preview-notes', 'Preview', `${contactsPath}/notes-preview`, 'POST'),
      action('close-request', 'Close', `${contactsPath}/closed-requests`, 'POST'),
    ],
  };
}

function contactResource(contact: FakeContact) {
  return {
    class: ['contact'],
    properties: { ...contact, notesBlocks: fakeBlocks(contact.notes) },
    links: [
      { rel: ['self'], href: contactHref(contact.contactId) },
      { rel: ['collection'], href: contactsPath },
      { rel: ['up'], href: sessionPath },
    ],
    actions: [
      ...changeActions(contact.contactId),
      ...(contact.linkVersion === undefined
        ? [
            action(
              'link-contact',
              'Link to this sender',
              `${contactHref(contact.contactId)}/link`,
              'POST',
            ),
          ]
        : []),
    ],
  };
}

function savedResource({ contactId, version }: { contactId: string; version: number }) {
  return {
    class: ['saved-contact'],
    properties: { contactId, version },
    links: [{ rel: ['item'], href: contactHref(contactId) }],
    actions: changeActions(contactId),
  };
}

function fakePlainText(notes: string): string {
  return fakeBlocks(notes)
    .map(({ inlines }) => inlines.map((inline) => inline.text).join(''))
    .join('\n');
}

/** A plain line goes on with the text above it, as on the server. */
function joinedLines(body: string): readonly string[] {
  const lines: string[] = [];
  let goesOn = false;
  for (const line of body.split('\n')) {
    const isBlank = line.trim() === '';
    if (goesOn && !isBlank && !/^(## |- |\d+\. )/.test(line)) {
      lines.push(`${lines.pop() ?? ''} ${line}`);
    } else {
      lines.push(line);
    }
    goesOn = !isBlank && !line.startsWith('## ');
  }
  return lines;
}

/** A stand-in for the server's parser that knows only the toolbar's Markdown. */
export function fakeBlocks(body: string) {
  return joinedLines(body)
    .filter((line) => line.trim() !== '')
    .map((line) => {
      const [, prefix = '', rest = ''] = /^(## |- |\d+\. )?(.*)$/.exec(line) ?? [];
      return {
        type: 'text',
        indent: 0,
        headingLevel: prefix === '## ' ? 2 : 0,
        marker: prefix === '- ' ? '•' : prefix === '## ' ? '' : prefix.trim(),
        inlines: rest
          .split(/(\*\*[^*]+\*\*|\*[^*]+\*)/)
          .filter((run) => run !== '')
          .map(fakeInline),
      };
    });
}

function fakeInline(run: string) {
  const isBold = /^\*\*[^*]+\*\*$/.test(run);
  const isItalic = /^\*[^*]+\*$/.test(run);
  const markLength = isBold ? 2 : Number(isItalic);
  return {
    text: run.slice(markLength, run.length - markLength),
    isBold,
    isItalic,
    isCode: false,
  };
}
