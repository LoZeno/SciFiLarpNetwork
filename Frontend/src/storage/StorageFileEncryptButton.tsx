import { HudButton } from '../hud/HudButton';
import { useLocale } from '../i18n/LocaleProvider';
import type { ExistingStorageItem } from './storageCommands';
import { useStorageEncryption } from './StorageEncryption';

/** **Encrypt**, unless a helper is already at work on the file. */
export function StorageFileEncryptButton({
  target,
  onEncrypt,
}: {
  readonly target: ExistingStorageItem;
  readonly onEncrypt: () => void;
}) {
  const { t } = useLocale();
  const { kept } = useStorageEncryption(target);
  return kept === null ? (
    <HudButton onClick={onEncrypt}>{t('encryption.encrypt')}</HudButton>
  ) : null;
}
