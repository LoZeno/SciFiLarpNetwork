import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';

/** Tells the owner that a helped encryption ran out while its pop-over was closed (SPEC-73), until they close it. */
export function EncryptionRanOut({
  name,
  onClose,
}: {
  /** Tells the button of one item from another's. */
  readonly name: string;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  return (
    <StatusMessage kind="warning">
      <p>{t('encryption.ranOut')}</p>
      <HudButton aria-label={`${t('common.close')}: ${name}`} onClick={onClose}>
        {t('common.close')}
      </HudButton>
    </StatusMessage>
  );
}
