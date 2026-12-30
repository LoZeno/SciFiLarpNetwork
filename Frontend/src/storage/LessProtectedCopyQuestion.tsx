import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { FrontLayer } from '../signedIn/FrontLayer';
import type { StorageCopies } from './storageCopies';

/** Asks before a copy is saved that is less protected than what it is copied from, with both levels when they are known. */
export function LessProtectedCopyQuestion({ copies }: { readonly copies: StorageCopies }) {
  const { t } = useLocale();
  const levels = copies.question?.levels ?? null;
  const text =
    levels === null
      ? t('encryption.copyWarning')
      : t('encryption.copyLowers')
          .replace('{0}', String(levels.levelBefore))
          .replace('{1}', String(levels.levelAfter));
  return (
    <FrontLayer
      open={copies.question !== null}
      size="question"
      label={text}
      onDismiss={copies.cancel}
    >
      <StatusMessage kind="warning" role="alert">
        <p>{text}</p>
        <div className="form-buttons">
          <HudButton variant="main" onClick={copies.saveAnyway}>
            {t('encryption.copyAnyway')}
          </HudButton>
          <HudButton onClick={copies.cancel}>{t('common.cancel')}</HudButton>
        </div>
      </StatusMessage>
    </FrontLayer>
  );
}
