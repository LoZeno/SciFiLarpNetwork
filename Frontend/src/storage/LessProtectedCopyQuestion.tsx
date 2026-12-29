import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { FrontLayer } from '../signedIn/FrontLayer';
import type { LessProtectedCopy } from './lessProtectedCopy';

/** Asks before a copy is saved that is less protected than what it is copied from, with both levels when they are known. */
export function LessProtectedCopyQuestion({
  open,
  copy,
  onSave,
  onCancel,
}: {
  readonly open: boolean;
  readonly copy: LessProtectedCopy | null;
  readonly onSave: () => void;
  readonly onCancel: () => void;
}) {
  const { t } = useLocale();
  const levels = copy?.levels ?? null;
  const text =
    levels === null
      ? t('encryption.copyWarning')
      : t('encryption.copyLowers')
          .replace('{0}', String(levels.levelBefore))
          .replace('{1}', String(levels.levelAfter));
  return (
    <FrontLayer open={open} size="question" label={text} onDismiss={onCancel}>
      <StatusMessage kind="warning" role="alert">
        <p>{text}</p>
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
