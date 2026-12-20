import { useEffect, useRef, useState } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import { ContentDisplay } from '../content/ContentDisplay';
import type { RequestPreview } from '../content/useContentPreview';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { LoadFailure, LoadingPanel } from '../networks/PlayerShell';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { alreadyRemoved, removeContact, targetOf } from './contactCommands';
import { ContactForm } from './ContactForm';
import { changedOnAnotherDeviceCode, loadContact, type Contact } from './contacts';

type ContactLoad =
  | { readonly state: 'loading' }
  | { readonly state: 'loaded'; readonly contact: Contact }
  | { readonly state: 'failed'; readonly code: string };

/** One contact: its details, its form while it is edited, and its removal. */
export function ContactView({
  href,
  requests,
  requestPreview,
  isLostAccess,
  onRemoved,
  onBack,
}: {
  readonly href: string;
  readonly requests: ClientRequests;
  readonly requestPreview: RequestPreview;
  readonly isLostAccess: (code: string) => boolean;
  readonly onRemoved: () => void;
  readonly onBack: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [attempt, setAttempt] = useState(0);
  const [editing, setEditing] = useState(false);
  const [load, setLoad] = useState<ContactLoad>({ state: 'loading' });
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;

  useEffect(() => {
    let active = true;
    setLoad({ state: 'loading' });
    loadContact(client, href).then(
      (contact) => {
        if (active) {
          setLoad({ state: 'loaded', contact });
        }
      },
      (error: unknown) => {
        const code = errorCodeOf(error);
        if (active && !isLostAccessRef.current(code)) {
          setLoad({ state: 'failed', code });
        }
      },
    );
    return () => {
      active = false;
    };
  }, [attempt, client, href]);

  const reload = () => setAttempt((count) => count + 1);

  if (load.state === 'loading') {
    return <LoadingPanel />;
  }

  if (load.state === 'failed') {
    return (
      <LoadFailure code={load.code} onRetry={reload}>
        <HudButton onClick={onBack}>{t('contacts.title')}</HudButton>
      </LoadFailure>
    );
  }

  const { contact } = load;
  if (editing) {
    return (
      <ContactForm
        target={targetOf(contact)}
        initialDraft={contact}
        requests={requests}
        requestPreview={requestPreview}
        isLostAccess={isLostAccess}
        onSaved={(saved) => {
          if (saved === alreadyRemoved) {
            onRemoved();
          } else {
            setEditing(false);
            reload();
          }
        }}
        onCancel={() => {
          setEditing(false);
          reload();
        }}
        onReload={reload}
      />
    );
  }

  return (
    <ContactDetails
      contact={contact}
      requests={requests}
      isLostAccess={isLostAccess}
      onEdit={() => setEditing(true)}
      onRemoved={onRemoved}
      onReload={reload}
      onBack={onBack}
    />
  );
}

function ContactDetails({
  contact,
  requests,
  isLostAccess,
  onEdit,
  onRemoved,
  onReload,
  onBack,
}: {
  readonly contact: Contact;
  readonly requests: ClientRequests;
  readonly isLostAccess: (code: string) => boolean;
  readonly onEdit: () => void;
  readonly onRemoved: () => void;
  readonly onReload: () => void;
  readonly onBack: () => void;
}) {
  const { t } = useLocale();
  const [confirming, setConfirming] = useState(false);
  return (
    <TitledPanel title={contact.name} className="contacts-panel">
      <p className="contact-address">
        {t('contacts.address')}: {contact.address}
      </p>
      {contact.notesBlocks.length > 0 && (
        <section className="contact-notes" aria-label={t('contacts.notes')}>
          <ContentDisplay blocks={contact.notesBlocks} />
        </section>
      )}
      {confirming ? (
        <ContactRemoval
          contact={contact}
          requests={requests}
          isLostAccess={isLostAccess}
          onRemoved={onRemoved}
          onReload={onReload}
          onCancel={() => setConfirming(false)}
        />
      ) : (
        <div className="form-buttons">
          <HudButton variant="main" onClick={onEdit}>
            {t('contacts.edit')}
          </HudButton>
          <HudButton onClick={() => setConfirming(true)}>{t('contacts.remove')}</HudButton>
          <HudButton onClick={onBack}>{t('contacts.title')}</HudButton>
        </div>
      )}
    </TitledPanel>
  );
}

/** Asks before it removes the contact. A refused removal has no typed text, so it only offers to reload. */
function ContactRemoval({
  contact,
  requests,
  isLostAccess,
  onRemoved,
  onReload,
  onCancel,
}: {
  readonly contact: Contact;
  readonly requests: ClientRequests;
  readonly isLostAccess: (code: string) => boolean;
  readonly onRemoved: () => void;
  readonly onReload: () => void;
  readonly onCancel: () => void;
}) {
  const { t } = useLocale();
  const [target, setTarget] = useState(() => targetOf(contact));
  const [removing, setRemoving] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);

  async function remove() {
    setRemoving(true);
    setFailure(null);
    try {
      await removeContact(requests, target, setTarget);
      onRemoved();
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (!isLostAccess(code)) {
        setFailure(code);
        setRemoving(false);
      }
    }
  }

  if (failure === changedOnAnotherDeviceCode) {
    return (
      <StatusMessage kind="error">
        <p>{t('errors.removalChangedOnAnotherDevice')}</p>
        <HudButton variant="main" onClick={onReload}>
          {t('common.reload')}
        </HudButton>
      </StatusMessage>
    );
  }

  return (
    <>
      {failure !== null && (
        <StatusMessage kind="error">
          <p>{t(errorMessageKey(failure))}</p>
        </StatusMessage>
      )}
      <StatusMessage kind="warning" role="alert">
        <p>{t('contacts.removeConfirmation')}</p>
        <div className="form-buttons">
          <HudButton variant="main" disabled={removing} onClick={() => void remove()}>
            {t('contacts.remove')}
          </HudButton>
          <HudButton disabled={removing} onClick={onCancel}>
            {t('common.cancel')}
          </HudButton>
        </div>
      </StatusMessage>
    </>
  );
}
