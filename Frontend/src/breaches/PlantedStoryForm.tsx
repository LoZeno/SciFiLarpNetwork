import { useId, useState } from 'react';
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
import { storageMediaAddress } from '../storage/storage';
import { previewStoryBody } from './breachNews';
import {
  plantStory,
  type BreachPlanting,
  type PlantedStoryDraft,
  type PlantingActions,
} from './breachPlanting';

const emptyDraft: PlantedStoryDraft = { title: '', byline: '', body: '' };
const noMedia = storageMediaAddress(null);

/** Where a hacker writes a false story, and the name it is signed with (SPEC-56). */
export function PlantedStoryForm({
  planting,
  actions,
  requests,
  isLostAccess,
  onPlanted,
  onCancel,
}: {
  readonly planting: BreachPlanting;
  readonly actions: PlantingActions;
  readonly requests: ClientRequests;
  readonly isLostAccess: (code: string) => boolean;
  readonly onPlanted: () => void;
  readonly onCancel: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const hintId = useId();
  const [draft, setDraft] = useState(emptyDraft);
  const { saving, disabled, failure, submit, cancel } = useFormSave({
    send: () => plantStory(requests, actions.plant, draft),
    hasChanges: Object.values(draft).some((text) => text !== ''),
    isLostAccess,
    onSaved: onPlanted,
  });
  const change = (values: Partial<PlantedStoryDraft>) =>
    setDraft((before) => ({ ...before, ...values }));

  return (
    <TitledPanel title={t('breach.plantStory')} className="storage-panel">
      <form className="storage-form" noValidate onSubmit={(event) => void submit(event)}>
        <HudField label={t('news.title')}>
          <input
            type="text"
            autoComplete="off"
            maxLength={planting.maximumTitleLength}
            value={draft.title}
            disabled={disabled}
            onChange={(event) => change({ title: event.currentTarget.value })}
          />
        </HudField>
        <HudField label={t('news.byline')}>
          <input
            type="text"
            autoComplete="off"
            maxLength={planting.maximumBylineLength}
            aria-describedby={hintId}
            value={draft.byline}
            disabled={disabled}
            onChange={(event) => change({ byline: event.currentTarget.value })}
          />
        </HudField>
        <p id={hintId} className="scanner-hint">
          {t('news.bylineHint')}
        </p>
        <ContentEditor
          label={t('news.body')}
          text={draft.body}
          disabled={disabled}
          onChange={(body) => change({ body })}
          requestPreview={(body) => previewStoryBody(client, actions.preview, body)}
          mediaAddress={noMedia}
        />
        {failure !== null && (
          <StatusMessage kind="error">
            <p>{t(errorMessageKey(failure))}</p>
          </StatusMessage>
        )}
        <div className="form-buttons">
          <HudButton variant="main" type="submit" disabled={disabled}>
            {t('breach.plantStory')}
          </HudButton>
          <HudButton
            disabled={disabled}
            onClick={() => {
              cancel();
              onCancel();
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
