import { useRef, useState, type FormEvent } from 'react';
import { ApiError } from '../api/client';
import type { ClientRequests } from '../api/clientRequests';
import type { SirenAction } from '../api/siren';
import { useLoad } from '../api/useLoad';
import { loadContact, loadContacts, previewNotes, type ContactList } from '../contacts/contacts';
import { ContentEditor } from '../content/ContentEditor';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine, LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { HudField } from '../hud/HudField';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { LoadFailure } from '../networks/PlayerShell';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { useUnsavedText } from '../signedIn/unsavedText';
import type { ReceivedMessage } from './mailbox';
import { addSender, linkSender, type SenderSaved, type SenderTarget } from './mailboxCommands';

export type { SenderSaved } from './mailboxCommands';

const canBeLinkedCode = 'errors.contactCanBeLinked';

/** A contact added by hand with the sender's address, which **Add to contacts** offers to link instead. */
interface Linkable {
  readonly contactId: string;
  readonly version: number;
}

/**
 * **Add to contacts** on a received message (WEBFORM-34): the contact form with the sender's address, which the
 * server takes from the message, and the sender's inbox name as the name. When a contact added by hand already has
 * that address, it offers to link that contact to the sender instead.
 * @param onListRead Receives the contact list once read, whose close action settles a lost answer.
 */
export function SenderContactForm({
  message,
  contactsHref,
  requests,
  isLostAccess,
  onListRead,
  onSaved,
  onCancel,
}: {
  readonly message: ReceivedMessage;
  readonly contactsHref: string;
  readonly requests: ClientRequests;
  readonly isLostAccess: (code: string) => boolean;
  readonly onListRead: (list: ContactList) => void;
  readonly onSaved: (saved: SenderSaved) => void;
  readonly onCancel: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [attempt, setAttempt] = useState(0);
  const load = useLoad(async () => {
    const list = await loadContacts(client, contactsHref);
    onListRead(list);
    return list;
  }, attempt);
  return (
    <TitledPanel title={t('mailbox.addToContacts')} className="contacts-panel">
      {load.state === 'loading' && <LoadingLine />}
      {load.state === 'failed' && (
        <LoadFailure code={load.code} onRetry={() => setAttempt((count) => count + 1)}>
          <HudButton onClick={onCancel}>{t('common.cancel')}</HudButton>
        </LoadFailure>
      )}
      {load.state === 'loaded' && (
        <SenderFields
          message={message}
          list={load.value}
          requests={requests}
          isLostAccess={isLostAccess}
          onSaved={onSaved}
          onCancel={onCancel}
        />
      )}
    </TitledPanel>
  );
}

function SenderFields({
  message,
  list,
  requests,
  isLostAccess,
  onSaved,
  onCancel,
}: {
  readonly message: ReceivedMessage;
  readonly list: ContactList;
  readonly requests: ClientRequests;
  readonly isLostAccess: (code: string) => boolean;
  readonly onSaved: (saved: SenderSaved) => void;
  readonly onCancel: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [name, setName] = useState(message.senderInboxName);
  const [notes, setNotes] = useState('');
  const [saving, setSaving] = useState(false);
  const [finished, setFinished] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);
  const [linkable, setLinkable] = useState<Linkable | null>(null);
  const pending = useRef<Promise<boolean> | null>(null);
  const target = useRef<SenderTarget>({
    state: 'new',
    add: message.addToContacts,
    messageId: message.messageId,
  });
  const linkAction = useRef<{ readonly contactId: string; readonly action: SirenAction } | null>(
    null,
  );
  const add = () =>
    addSender(requests, target.current, name, notes, (current) => {
      target.current = current;
    });
  useUnsavedText(!finished && (name !== message.senderInboxName || notes !== ''), {
    save: () => save(add),
    isSaving: () => pending.current !== null,
  });

  /** Joins a save that is still waiting for its answer, so the same contact is never sent twice. */
  function save(command: () => Promise<SenderSaved>): Promise<boolean> {
    pending.current ??= carryOut(command).finally(() => {
      pending.current = null;
    });
    return pending.current;
  }

  async function carryOut(command: () => Promise<SenderSaved>): Promise<boolean> {
    setSaving(true);
    setFailure(null);
    try {
      const saved = await command();
      setFinished(true);
      onSaved(saved);
      return true;
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (isLostAccess(code)) {
        return false;
      }
      if (code === canBeLinkedCode) {
        setLinkable(linkableOf(error));
      } else if (isRefusal(error)) {
        setLinkable(null);
      }
      // After a lost answer the link offer stays: the link may not have been saved, and sending it again is safe.
      setFailure(code);
      setSaving(false);
      return false;
    }
  }

  async function link(linked: Linkable): Promise<SenderSaved> {
    // A link whose answer was lost may have been saved, and a linked contact no longer offers the action; the one
    // read first is kept so the repeat goes out with the same request id.
    if (linkAction.current?.contactId !== linked.contactId) {
      const contact = list.contacts.find(({ contactId }) => contactId === linked.contactId);
      const action = contact === undefined ? null : (await loadContact(client, contact.href)).link;
      if (action === null) {
        throw new ApiError(404, 'errors.notFound');
      }
      linkAction.current = { contactId: linked.contactId, action };
    }
    await linkSender(requests, linkAction.current.action, linked.version, message.messageId);
    return 'linked';
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    if (!saving && !finished) {
      void save(add);
    }
  }

  const disabled = saving || finished;
  return (
    <form className="contact-form" noValidate onSubmit={submit}>
      <HudField label={t('contacts.name')}>
        <input
          type="text"
          autoComplete="off"
          value={name}
          disabled={disabled}
          onChange={(event) => setName(event.currentTarget.value)}
        />
      </HudField>
      <p className="contact-address">
        {t('contacts.address')}: {message.senderAddress}
      </p>
      <ContentEditor
        label={t('contacts.notes')}
        text={notes}
        disabled={disabled}
        onChange={setNotes}
        requestPreview={(text) => previewNotes(client, list.preview, text)}
      />
      {failure !== null && (
        <StatusMessage kind={linkable === null ? 'error' : 'warning'} role="alert">
          <p>{t(errorMessageKey(failure))}</p>
          {linkable !== null && (
            <HudButton
              variant="main"
              disabled={disabled}
              onClick={() => void save(() => link(linkable))}
            >
              {t('contacts.link')}
            </HudButton>
          )}
        </StatusMessage>
      )}
      <div className="form-buttons">
        <HudButton variant="main" type="submit" disabled={disabled || linkable !== null}>
          {t('common.save')}
        </HudButton>
        <HudButton
          disabled={disabled}
          onClick={() => {
            setFinished(true);
            onCancel();
          }}
        >
          {t('common.cancel')}
        </HudButton>
        {saving && <LoadingSign />}
      </div>
    </form>
  );
}

/** Only a refusal says that nothing was saved; after any other failure the request may have been carried out. */
function isRefusal(error: unknown): boolean {
  return error instanceof ApiError && error.status >= 400 && error.status < 500;
}

/** The one contact the refusal names, with the version it was refused at. */
function linkableOf(error: unknown): Linkable | null {
  if (!(error instanceof ApiError)) {
    return null;
  }
  const contactId = error.details.contactIds?.[0];
  const version = Number(error.details.versions?.[0]);
  return contactId === undefined || !Number.isInteger(version) ? null : { contactId, version };
}
