import { useState } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import { ContentEditor } from '../content/ContentEditor';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { HudField } from '../hud/HudField';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { useFormSave } from '../signedIn/useFormSave';
import { changedOnAnotherDeviceCode, storageMediaAddress } from '../storage/storage';
import {
  changeStory,
  previewStoryBody,
  type BreachStory,
  type BreachStoryEditing,
  type StoryDraft,
  type StoryVersion,
} from './breachNews';

/** Where a hacker writes the new title and text of a story they have opened (WEBFORM-14). */
export function BreachStoryForm({
  story,
  editing,
  requests,
  isLostAccess,
  onSaved,
  onCancel,
  onReload,
}: {
  readonly story: BreachStory;
  readonly editing: BreachStoryEditing;
  readonly requests: ClientRequests;
  readonly isLostAccess: (code: string) => boolean;
  readonly onSaved: () => void;
  /** Receives whether a save was tried: the story may have changed, or may have been locked again. */
  readonly onCancel: (hasTriedToSave: boolean) => void;
  /** Reads the story again, which replaces the typed text. */
  readonly onReload: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [draft, setDraft] = useState<StoryDraft>({ title: story.title, body: editing.body });
  const [current, setCurrent] = useState<StoryVersion>(story);
  const { saving, disabled, failure, submit, cancel } = useFormSave({
    send: () => changeStory(requests, current, editing.change, draft, setCurrent),
    hasChanges: draft.title !== story.title || draft.body !== editing.body,
    isLostAccess,
    onSaved,
  });

  return (
    <TitledPanel title={t('breach.changeStory')} className="storage-panel">
      <form className="storage-form" noValidate onSubmit={(event) => void submit(event)}>
        <HudField label={t('news.title')}>
          <input
            type="text"
            autoComplete="off"
            value={draft.title}
            disabled={disabled}
            onChange={(event) => {
              const title = event.currentTarget.value;
              setDraft((before) => ({ ...before, title }));
            }}
          />
        </HudField>
        <ContentEditor
          label={t('news.body')}
          text={draft.body}
          disabled={disabled}
          onChange={(body) => setDraft((before) => ({ ...before, body }))}
          requestPreview={(body) => previewStoryBody(client, editing.preview, body)}
          mediaAddress={storageMediaAddress(story.mediaContent)}
        />
        {failure !== null && (
          <StatusMessage kind="error">
            <p>{t(errorMessageKey(failure))}</p>
            {failure === changedOnAnotherDeviceCode && (
              <HudButton onClick={onReload}>{t('common.reload')}</HudButton>
            )}
          </StatusMessage>
        )}
        <div className="form-buttons">
          <HudButton variant="main" type="submit" disabled={disabled}>
            {t('common.save')}
          </HudButton>
          <HudButton disabled={disabled} onClick={() => onCancel(cancel())}>
            {t('common.cancel')}
          </HudButton>
          {saving && <LoadingSign />}
        </div>
      </form>
    </TitledPanel>
  );
}
