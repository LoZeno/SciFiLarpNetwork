import { LockMark } from '../hud/LockMark';
import { useLocale } from '../i18n/LocaleProvider';

/** Marks something encrypted with its level; nothing at level 0. */
export function EncryptionMark({ level, id }: { readonly level: number; readonly id?: string }) {
  const { t } = useLocale();
  return level === 0 ? null : (
    <LockMark {...(id === undefined ? {} : { id })}>
      {t('encryption.lockLevel').replace('{0}', String(level))}
    </LockMark>
  );
}
