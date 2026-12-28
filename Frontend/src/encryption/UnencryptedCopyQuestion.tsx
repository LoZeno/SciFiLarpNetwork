import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { FrontLayer } from '../signedIn/FrontLayer';

/** Asks before a copy is saved that is not encrypted, as what it is copied from is. */
export function UnencryptedCopyQuestion({
  open,
  onSave,
  onCancel,
}: {
  readonly open: boolean;
  readonly onSave: () => void;
  readonly onCancel: () => void;
}) {
  const { t } = useLocale();
  return (
    <FrontLayer
      open={open}
      size="question"
      label={t('encryption.copyWarning')}
      onDismiss={onCancel}
    >
      <StatusMessage kind="warning" role="alert">
        <p>{t('encryption.copyWarning')}</p>
        <div className="form-buttons">
          <HudButton variant="main" onClick={onSave}>
            {t('encryption.copyAnyway')}
          </HudButton>
          <HudButton onClick={onCancel}>{t('common.cancel')}</HudButton>
        </div>
      </StatusMessage>
    </FrontLayer>
  );
}
