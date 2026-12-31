import { EncryptionMark } from '../encryption/EncryptionMark';
import { LockMark } from '../hud/LockMark';
import { useLocale } from '../i18n/LocaleProvider';

/** Says that something needs a challenge, with its level only when the server told it (SPEC-26). */
export function BreachLock({ level }: { readonly level: number | null }) {
  const { t } = useLocale();
  return level === null ? (
    <LockMark>{t('datapadReader.locked')}</LockMark>
  ) : (
    <EncryptionMark level={level} />
  );
}
