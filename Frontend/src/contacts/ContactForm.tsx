import { useEffect, useRef, useState, type FormEvent } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import { ContentEditor } from '../content/ContentEditor';
import type { RequestPreview } from '../content/useContentPreview';
import { LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { HudField } from '../hud/HudField';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { useUnsavedText } from '../signedIn/unsavedText';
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

type SaveResult = SavedContact | typeof alreadyRemoved;

function isSameDraft(one: ContactDraft, other: ContactDraft): boolean {
  return one.name === other.name && one.address === other.address && one.notes === other.notes;
}

/**
 * Where a contact is typed, new or edited. Every refusal keeps the typed text; after a change on another device only
 * the **Reload** button, which the player presses after copying the text, replaces it. Every other way out asks about
 * unsaved text, except **Cancel**, which already means not saving (SPEC-58).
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
  readonly onSaved: (saved: SaveResult) => void;
  /** Receives whether a save was tried: when its answer was lost, it may have changed the contact. */
  readonly onCancel: (hasTriedToSave: boolean) => void;
  /** Receives the contact to read again, which a new one has become when its lost add turned out to be saved. */
  readonly onReload: (contact: ExistingContact) => void;
}) {
  const { t } = useLocale();
  const [current, setCurrent] = useState(target);
  const [startingDraft] = useState(initialDraft);
  const [draft, setDraft] = useState(initialDraft);
  const [saving, setSaving] = useState(false);
  const [finished, setFinished] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);
  const pendingSave = useRef<Promise<SaveResult | null> | null>(null);
  const hasTriedToSave = useRef(false);
  const isMounted = useIsMounted();
  const disabled = saving || finished;
  useUnsavedText(!finished && !isSameDraft(draft, startingDraft), {
    save: saveBeforeLeaving,
    isSaving: () => pendingSave.current !== null,
  });

  function change(values: Partial<ContactDraft>) {
    setDraft((typed) => ({ ...typed, ...values }));
  }

  async function send(): Promise<SaveResult | null> {
    hasTriedToSave.current = true;
    setSaving(true);
    setFailure(null);
    try {
      return await saveContact(requests, current, draft, setCurrent);
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (!isLostAccess(code)) {
        setFailure(code);
        setSaving(false);
      }
      return null;
    }
  }

  /** Joins a save that is still waiting for its answer, so the same text is never sent twice. */
  function save(): Promise<SaveResult | null> {
    pendingSave.current ??= send().finally(() => {
      pendingSave.current = null;
    });
    return pendingSave.current;
  }

  function finish(saved: SaveResult) {
    if (isMounted.current) {
      setFinished(true);
      onSaved(saved);
    }
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (disabled) {
      return;
    }

    const saved = await save();
    if (saved !== null) {
      finish(saved);
    }
  }

  /** A contact that turns out removed leaves no text to keep, so the player goes on to what they chose. */
  async function saveBeforeLeaving(): Promise<boolean> {
    const saved = await save();
    if (saved === alreadyRemoved) {
      finish(saved);
    }
    return saved !== null;
  }

  return (
    <TitledPanel
      title={t(target.state === 'new' ? 'contacts.add' : 'contacts.edit')}
      className="contacts-panel"
    >
      <form className="contact-form" noValidate onSubmit={(event) => void submit(event)}>
        <HudField label={t('contacts.name')}>
          <input
            type="text"
            autoComplete="off"
            value={draft.name}
            disabled={disabled}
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
            disabled={disabled}
            onChange={(event) => change({ address: typedAddress(event.currentTarget.value) })}
          />
        </HudField>
        <ContentEditor
          label={t('contacts.notes')}
          text={draft.notes}
          disabled={disabled}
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
          <HudButton variant="main" type="submit" disabled={disabled}>
            {t('common.save')}
          </HudButton>
          <HudButton
            disabled={disabled}
            onClick={() => {
              setFinished(true);
              onCancel(hasTriedToSave.current);
            }}
          >
            {t('common.cancel')}
          </HudButton>
          {saving && <LoadingSign />}
        </div>
      </form>
    </TitledPanel>
  );
}

function useIsMounted() {
  const isMounted = useRef(false);
  useEffect(() => {
    isMounted.current = true;
    return () => {
      isMounted.current = false;
    };
  }, []);
  return isMounted;
}
