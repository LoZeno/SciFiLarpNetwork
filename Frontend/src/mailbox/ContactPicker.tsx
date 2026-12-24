import { useState } from 'react';
import { useLoad } from '../api/useLoad';
import { loadContacts, searchContacts, type ContactSummary } from '../contacts/contacts';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { HudField } from '../hud/HudField';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';

/** The inbox's contacts as they are now, to choose a recipient from, with the search of the contact list. */
export function ContactPicker({
  href,
  onPick,
  onClose,
}: {
  readonly href: string;
  readonly onPick: (contact: ContactSummary) => void;
  readonly onClose: () => void;
}) {
  const { t, locale } = useLocale();
  const client = useDeviceApiClient();
  const [attempt, setAttempt] = useState(0);
  const [search, setSearch] = useState('');
  const load = useLoad(() => loadContacts(client, href), attempt);
  return (
    <TitledPanel title={t('mailbox.chooseContact')} className="mailbox-panel">
      {load.state === 'loading' && <LoadingLine />}
      {load.state === 'failed' && (
        <LoadFailure code={load.code} onRetry={() => setAttempt((count) => count + 1)} />
      )}
      {load.state === 'loaded' && load.value.contacts.length === 0 && (
        <p role="status">{t('contacts.empty')}</p>
      )}
      {load.state === 'loaded' && load.value.contacts.length > 0 && (
        <>
          <HudField label={t('contacts.search')}>
            <input
              type="search"
              autoComplete="off"
              value={search}
              onChange={(event) => setSearch(event.currentTarget.value)}
            />
          </HudField>
          <ContactChoices
            contacts={searchContacts(load.value.contacts, search, locale)}
            onPick={onPick}
          />
        </>
      )}
      <div className="form-buttons">
        <HudButton onClick={onClose}>{t('common.cancel')}</HudButton>
      </div>
    </TitledPanel>
  );
}

function ContactChoices({
  contacts,
  onPick,
}: {
  readonly contacts: readonly ContactSummary[];
  readonly onPick: (contact: ContactSummary) => void;
}) {
  const { t } = useLocale();
  return contacts.length === 0 ? (
    <p role="status">{t('common.noResults')}</p>
  ) : (
    <ul className="contact-list">
      {contacts.map((contact) => (
        <li key={contact.contactId}>
          <button
            type="button"
            className="contact-row hud-cut hud-frame hud-inset"
            onClick={() => onPick(contact)}
          >
            <span className="contact-row-heading">
              <span className="contact-row-name">{contact.name}</span>
              <span>{contact.address}</span>
            </span>
          </button>
        </li>
      ))}
    </ul>
  );
}
