import { useState } from 'react';
import { HudButton } from '../hud/HudButton';
import { HudField } from '../hud/HudField';
import { SuccessNotice } from '../hud/SuccessNotice';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { searchContacts, type ContactSummary } from './contacts';

/**
 * The contacts by name, with a search. `removed` says that the player has just removed one. The search is the key of
 * the list, so that every search shows its results from the top.
 */
export function ContactListPanel({
  contacts,
  search,
  removed,
  onRemovedClosed,
  onSearch,
  onOpen,
  onAdd,
}: {
  readonly contacts: readonly ContactSummary[];
  readonly search: string;
  readonly removed: boolean;
  readonly onRemovedClosed: () => void;
  readonly onSearch: (search: string) => void;
  readonly onOpen: (contact: ContactSummary) => void;
  readonly onAdd: () => void;
}) {
  const { t, locale } = useLocale();
  const [hasSearched, setHasSearched] = useState(false);
  const found = searchContacts(contacts, search, locale);
  return (
    <TitledPanel title={t('contacts.title')} className="contacts-panel list-panel">
      {removed && (
        <SuccessNotice onClose={onRemovedClosed}>
          <p>{t('contacts.removed')}</p>
        </SuccessNotice>
      )}
      {contacts.length === 0 ? (
        <p role="status">{t('contacts.empty')}</p>
      ) : (
        <>
          <HudField label={t('contacts.search')}>
            <input
              type="search"
              autoComplete="off"
              value={search}
              onChange={(event) => {
                setHasSearched(true);
                onSearch(event.currentTarget.value);
              }}
            />
          </HudField>
          {found.length === 0 && <p role="status">{t('common.noResults')}</p>}
          <ul key={search} className={hasSearched ? 'contact-list' : 'contact-list hud-arrivals'}>
            {found.map((contact) => (
              <li key={contact.contactId}>
                <button
                  type="button"
                  className="contact-row hud-cut hud-frame hud-inset"
                  onClick={() => onOpen(contact)}
                >
                  <span className="contact-row-heading">
                    <span className="contact-row-name">{contact.name}</span>
                    <span>{contact.address}</span>
                  </span>
                  <span className="contact-row-notes">{contact.notesFirstLine}</span>
                </button>
              </li>
            ))}
          </ul>
        </>
      )}
      <div className="list-panel-actions">
        <HudButton variant="main" onClick={onAdd}>
          {t('contacts.add')}
        </HudButton>
      </div>
    </TitledPanel>
  );
}
