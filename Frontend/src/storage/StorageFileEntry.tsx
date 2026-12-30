import { useEffect, useRef } from 'react';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import type { StorageFolder } from './storage';
import type { ExistingStorageItem } from './storageCommands';
import { useStorageEncryption, type StorageEncryptionPurpose } from './StorageEncryption';

/**
 * A new file that was written for an encrypted folder waits in the top folder (SPEC-73). It asks by itself for the
 * encryption that moves it, and again when the player wants to.
 */
export function StorageFileEntry({
  target,
  folder,
  onEncrypt,
}: {
  readonly target: ExistingStorageItem;
  readonly folder: StorageFolder;
  readonly onEncrypt: (purpose: StorageEncryptionPurpose) => void;
}) {
  const { t } = useLocale();
  const { kept } = useStorageEncryption(target);
  const text = t('encryption.savedAtTop').replace('{0}', () => folder.name);
  const encrypt = useRef(() => {});
  encrypt.current = () =>
    onEncrypt({ destination: { folderId: folder.folderId, name: folder.name }, intro: text });
  const hasAsked = useRef(false);

  useEffect(() => {
    if (!hasAsked.current) {
      hasAsked.current = true;
      encrypt.current();
    }
  }, []);

  return kept === null ? (
    <StatusMessage kind="warning">
      <p>{text}</p>
      <HudButton variant="main" onClick={() => encrypt.current()}>
        {t('encryption.encryptAndMove')}
      </HudButton>
    </StatusMessage>
  ) : null;
}
