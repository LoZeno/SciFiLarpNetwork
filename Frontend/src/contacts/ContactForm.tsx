import { useState, type FormEvent } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import { ContentEditor } from '../content/ContentEditor';
import type { RequestPreview } from '../content/useContentPreview';
import { HudButton } from '../hud/HudButton';
import { HudField } from '../hud/HudField';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import {
  alreadyRemoved,
  saveContact,
  type ContactTarget,
  type ExistingContact,
  type SavedContact,
} from './contactCommands';
import {
  changedOnAnotherDeviceCode,
  emptyDraft,
  typedAddress,
  type ContactDraft,
} from './contacts';

/**
 * Where a contact is typed, new or edited. Every refusal keeps the typed text; after a change on another device only
 * the **Reload** button, which the player presses after copying the text, replaces it.
 */
export function ContactForm({
  target,
  initialDraft = emptyDraft,
  requests,
  requestPreview,
  isLostAccess,
  onSaved,
  onCancel,
  onReload,
}: {
  readonly target: ContactTarget;
  readonly initialDraft?: ContactDraft;
  readonly requests: ClientRequests;
  readonly requestPreview: RequestPreview;
  readonly isLostAccess: (code: string) => boolean;
  readonly onSaved: (saved: SavedContact | typeof alreadyRemoved) => void;
  readonly onCancel: () => void;
  /** Receives the contact to read again, which a new one has become when its lost add turned out to be saved. */
  readonly onReload: (contact: ExistingContact) => void;
}) {
  const { t } = useLocale();
  const [current, setCurrent] = useState(target);
  const [draft, setDraft] = useState(initialDraft);
  const [saving, setSaving] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);

  function change(values: Partial<ContactDraft>) {
    setDraft((typed) => ({ ...typed, ...values }));
  }

  async function save(event: FormEvent) {
    event.preventDefault();
    if (saving) {
      return;
    }

    setSaving(true);
    setFailure(null);
    try {
      onSaved(await saveContact(requests, current, draft, setCurrent));
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (!isLostAccess(code)) {
        setFailure(code);
        setSaving(false);
      }
    }
  }

  return (
    <TitledPanel
      title={t(target.state === 'new' ? 'contacts.add' : 'contacts.edit')}
      className="contacts-panel"
    >
      <form className="contact-form" noValidate onSubmit={(event) => void save(event)}>
        <HudField label={t('contacts.name')}>
          <input
            type="text"
            autoComplete="off"
            value={draft.name}
            disabled={saving}
            onChange={(event) => change({ name: event.currentTarget.value })}
          />
        </HudField>
        <HudField label={t('contacts.address')}>
          <input
            type="text"
            autoComplete="off"
            autoCapitalize="none"
            spellCheck={false}
            placeholder={t('contacts.addressPlaceholder')}
            value={draft.address}
            disabled={saving}
            onChange={(event) =>
              change({ address: typedAddress(draft.address, event.currentTarget.value) })
            }
          />
        </HudField>
        <ContentEditor
          label={t('contacts.notes')}
          text={draft.notes}
          disabled={saving}
          onChange={(notes) => change({ notes })}
          requestPreview={requestPreview}
        />
        {failure !== null && (
          <StatusMessage kind="error">
            <p>{t(errorMessageKey(failure))}</p>
            {failure === changedOnAnotherDeviceCode && current.state === 'existing' && (
              <HudButton onClick={() => onReload(current)}>{t('common.reload')}</HudButton>
            )}
          </StatusMessage>
        )}
        <div className="form-buttons">
          <HudButton variant="main" type="submit" disabled={saving}>
            {t('common.save')}
          </HudButton>
          <HudButton disabled={saving} onClick={onCancel}>
            {t('common.cancel')}
          </HudButton>
        </div>
      </form>
    </TitledPanel>
  );
}
