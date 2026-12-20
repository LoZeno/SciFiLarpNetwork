import type { ReactNode } from 'react';
import { HudButton } from '../hud/HudButton';
import { HudField } from '../hud/HudField';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { searchContacts, type ContactSummary } from './contacts';

/** The contacts by name, with a search. `removed` says that the player has just removed one. */
export function ContactListPanel({
  contacts,
  search,
  removed,
  homeLink,
  onSearch,
  onOpen,
  onAdd,
}: {
  readonly contacts: readonly ContactSummary[];
  readonly search: string;
  readonly removed: boolean;
  readonly homeLink: ReactNode;
  readonly onSearch: (search: string) => void;
  readonly onOpen: (contact: ContactSummary) => void;
  readonly onAdd: () => void;
}) {
  const { t, locale } = useLocale();
  const found = searchContacts(contacts, search, locale);
  return (
    <TitledPanel title={t('contacts.title')} className="contacts-panel">
      {removed && (
        <StatusMessage kind="success">
          <p>{t('contacts.removed')}</p>
        </StatusMessage>
      )}
      <HudButton variant="main" onClick={onAdd}>
        {t('contacts.add')}
      </HudButton>
      {contacts.length === 0 ? (
        <p role="status">{t('contacts.empty')}</p>
      ) : (
        <>
          <HudField label={t('contacts.search')}>
            <input
              type="search"
              autoComplete="off"
              value={search}
              onChange={(event) => onSearch(event.currentTarget.value)}
            />
          </HudField>
          {found.length === 0 && <p role="status">{t('common.noResults')}</p>}
          <ul className="contact-list">
            {found.map((contact) => (
              <li key={contact.contactId}>
                <button
                  type="button"
                  className="contact-row hud-cut hud-frame hud-inset"
                  onClick={() => onOpen(contact)}
                >
                  <span className="contact-row-name">{contact.name}</span>
                  <span className="contact-row-address">{contact.address}</span>
                  <span className="contact-row-notes">{firstLine(contact.notesText)}</span>
                </button>
              </li>
            ))}
          </ul>
        </>
      )}
      {homeLink}
    </TitledPanel>
  );
}

function firstLine(text: string): string {
  return text.split('\n').find((line) => line.trim() !== '') ?? '';
}
