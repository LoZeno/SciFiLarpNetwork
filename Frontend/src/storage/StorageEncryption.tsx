import type { ClientRequests } from '../api/clientRequests';
import { EncryptionPopOver } from '../encryption/EncryptionPopOver';
import { encryptItem, type ExistingStorageItem } from './storageCommands';

/** **Encrypt** on a folder or file of the Storage. */
export function StorageEncryption({
  open,
  target,
  name,
  requests,
  isLostAccess,
  onEncrypted,
  onClose,
}: {
  readonly open: boolean;
  readonly target: ExistingStorageItem;
  readonly name: string;
  readonly requests: ClientRequests;
  readonly isLostAccess: (code: string) => boolean;
  /** Receives the item's version after the encryption, and the level the helper gave. */
  readonly onEncrypted: (version: number, level: number) => void;
  readonly onClose: (isOutdated: boolean) => void;
}) {
  return (
    <EncryptionPopOver
      open={open}
      name={name}
      request={target.actions.requestEncryption}
      encrypt={(encryptionRequestId, comparison) =>
        encryptItem(requests, target, encryptionRequestId, comparison)
      }
      isLostAccess={isLostAccess}
      onEncrypted={onEncrypted}
      onClose={onClose}
    />
  );
}
