import { useEffect, useRef, useState } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import { useLoad } from '../api/useLoad';
import { ContentDisplay } from '../content/ContentDisplay';
import type { RequestPreview } from '../content/useContentPreview';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { usePanelResize } from '../hud/usePanelResize';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { LoadFailure } from '../networks/PlayerShell';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { FrontLayer } from '../signedIn/FrontLayer';
import { alreadyRemoved, removeContact, targetOf } from './contactCommands';
import { ContactForm } from './ContactForm';
import { changedOnAnotherDeviceCode, loadContact, type Contact } from './contacts';

/** `closing` keeps a saved form in view until the contact has been read again, and then shows the details. */
type FormState = 'closed' | 'open' | 'closing';

/**
 * One contact in a panel in front of the list: its details, and its form while it is edited. The panel grows from one
 * into the other and shrinks back (SPEC-58).
 */
export function ContactView({
  href,
  requests,
  requestPreview,
  isLostAccess,
  onChanged,
  onRemoved,
  onClose,
}: {
  readonly href: string;
  readonly requests: ClientRequests;
  readonly requestPreview: RequestPreview;
  readonly isLostAccess: (code: string) => boolean;
  readonly onChanged: () => void;
  readonly onRemoved: () => void;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [attempt, setAttempt] = useState(0);
  const [form, setForm] = useState<FormState>('closed');
  const load = useLoad(() => loadContact(client, href), attempt);
  const lastContact = useRef<Contact | null>(null);
  if (load.state === 'loaded') {
    lastContact.current = load.value;
  }
  const failedCode = load.state === 'failed' ? load.code : null;
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;

  useEffect(() => {
    if (failedCode !== null) {
      isLostAccessRef.current(failedCode);
    }
  }, [failedCode]);

  const reload = () => setAttempt((count) => count + 1);
  const isReturning = form === 'closing' && load.state === 'loading';
  const contact = load.state === 'loaded' ? load.value : isReturning ? lastContact.current : null;
  const showsForm = contact !== null && (form === 'open' || isReturning);
  const { box, rememberHeight } = usePanelResize(showsForm);

  function closeSavedForm() {
    rememberHeight();
    setForm('closing');
    reload();
  }

  function cancelForm(hasTriedToSave: boolean) {
    rememberHeight();
    setForm('closed');
    if (hasTriedToSave) {
      reload();
    }
  }

  /** A form that was closing stays closed: its contact holds the values from before the save. */
  function retry() {
    setForm((current) => (current === 'closing' ? 'closed' : current));
    reload();
  }

  return (
    <div ref={box} className="front-panel">
      {load.state === 'failed' && (
        <LoadFailure code={load.code} onRetry={retry}>
          <HudButton onClick={onClose}>{t('common.close')}</HudButton>
        </LoadFailure>
      )}
      {load.state !== 'failed' && contact === null && <LoadingLine />}
      {contact !== null && showsForm && (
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
              onChanged();
              closeSavedForm();
            }
          }}
          onCancel={cancelForm}
          onReload={reload}
        />
      )}
      {contact !== null && !showsForm && (
        <ContactDetails
          contact={contact}
          requests={requests}
          isLostAccess={isLostAccess}
          onEdit={() => {
            rememberHeight();
            setForm('open');
          }}
          onRemoved={onRemoved}
          onReload={() => {
            setForm('closed');
            reload();
          }}
          onClose={onClose}
        />
      )}
    </div>
  );
}

function ContactDetails({
  contact,
  requests,
  isLostAccess,
  onEdit,
  onRemoved,
  onReload,
  onClose,
}: {
  readonly contact: Contact;
  readonly requests: ClientRequests;
  readonly isLostAccess: (code: string) => boolean;
  readonly onEdit: () => void;
  readonly onRemoved: () => void;
  readonly onReload: () => void;
  readonly onClose: () => void;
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
      <div className="form-buttons">
        <HudButton variant="main" onClick={onEdit}>
          {t('contacts.edit')}
        </HudButton>
        <HudButton onClick={() => setConfirming(true)}>{t('contacts.remove')}</HudButton>
        <HudButton onClick={onClose}>{t('common.close')}</HudButton>
      </div>
      <ContactRemoval
        open={confirming}
        contact={contact}
        requests={requests}
        isLostAccess={isLostAccess}
        onRemoved={onRemoved}
        onReload={onReload}
        onCancel={() => setConfirming(false)}
      />
    </TitledPanel>
  );
}

/** Asks before it removes the contact. A removal refused as out of date has no typed text, so every way out reloads. */
function ContactRemoval({
  open,
  contact,
  requests,
  isLostAccess,
  onRemoved,
  onReload,
  onCancel,
}: {
  readonly open: boolean;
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

  function cancel() {
    if (!removing) {
      setFailure(null);
      onCancel();
    }
  }

  const isOutdated = failure === changedOnAnotherDeviceCode;

  return (
    <FrontLayer
      open={open}
      size="question"
      label={t('contacts.removeConfirmation')}
      onDismiss={isOutdated ? onReload : cancel}
    >
      {isOutdated ? (
        <StatusMessage kind="error">
          <p>{t('errors.removalChangedOnAnotherDevice')}</p>
          <HudButton variant="main" onClick={onReload}>
            {t('common.reload')}
          </HudButton>
        </StatusMessage>
      ) : (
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
              <HudButton disabled={removing} onClick={cancel}>
                {t('common.cancel')}
              </HudButton>
            </div>
          </StatusMessage>
        </>
      )}
    </FrontLayer>
  );
}
