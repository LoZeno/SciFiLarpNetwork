import { useState } from 'react';
import { ApiError } from '../api/client';
import type { ClientRequests } from '../api/clientRequests';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { EncryptionInProgress } from '../encryption/EncryptionInProgress';
import { EncryptionPopOver } from '../encryption/EncryptionPopOver';
import { EncryptionRanOut } from '../encryption/EncryptionRanOut';
import type { EncryptionComparison } from '../encryption/encryptionRequest';
import { useKeptEncryption, type MoveDestination } from '../encryption/keptEncryptions';
import { useLocale } from '../i18n/LocaleProvider';
import { alreadyRemoved, encryptItem, moveItem, type ExistingStorageItem } from './storageCommands';

/** What is being encrypted: the item where it is, or on its way into an encrypted folder. */
export interface StorageEncryptionPurpose {
  readonly destination: MoveDestination | null;
  /** Said above the request, such as why it is needed. */
  readonly intro?: string;
}

export const encryptInPlace: StorageEncryptionPurpose = { destination: null };

/** What an encryption did, for the notice about it. */
export interface EncryptedStorageItem {
  /** The item's version now. */
  readonly version: number;
  readonly level: number;
  readonly hasMoved: boolean;
}

/** The request of a folder or file that a helper has opened, and what the player can do with it meanwhile. */
export function useStorageEncryption(target: ExistingStorageItem) {
  return useKeptEncryption(useDeviceApiClient(), subjectOf(target));
}

/** **Encrypt** on a folder or file of the Storage, which may also move it into an encrypted folder (SPEC-73). */
export function StorageEncryption({
  purpose,
  target,
  name,
  requests,
  isLostAccess,
  onContinue,
  onEncrypted,
  onClose,
}: {
  /** `null` while its pop-over is closed. */
  readonly purpose: StorageEncryptionPurpose | null;
  readonly target: ExistingStorageItem;
  readonly name: string;
  readonly requests: ClientRequests;
  readonly isLostAccess: (code: string) => boolean;
  /** The player goes on with a request that waited while the pop-over was closed. */
  readonly onContinue: (purpose: StorageEncryptionPurpose) => void;
  readonly onEncrypted: (encrypted: EncryptedStorageItem) => void;
  readonly onClose: (isOutdated: boolean) => void;
}) {
  const { kept, drop, giveUp } = useStorageEncryption(target);
  const [hasRunOut, setHasRunOut] = useState(false);
  const destination = purpose?.destination ?? null;

  if (hasRunOut && purpose !== null) {
    setHasRunOut(false);
  }

  async function encrypt(encryptionRequestId: string, comparison: EncryptionComparison) {
    if (destination === null) {
      return encryptItem(requests, target, encryptionRequestId, comparison);
    }
    const moved = await moveItem(
      requests,
      { ...target, version: comparison.version },
      destination.folderId,
      comparison,
      () => undefined,
      encryptionRequestId,
    );
    if (moved === alreadyRemoved) {
      throw new ApiError(404, 'errors.notFound');
    }
    return moved;
  }

  return (
    <>
      {kept !== null && (
        <EncryptionInProgress
          key={kept.href}
          href={kept.href}
          name={name}
          isPaused={purpose !== null}
          onContinue={() => onContinue({ destination: kept.destination })}
          onCancel={giveUp}
          onOver={(ranOut) => {
            setHasRunOut(ranOut);
            drop();
          }}
        />
      )}
      {hasRunOut && <EncryptionRanOut name={name} onClose={() => setHasRunOut(false)} />}
      <EncryptionPopOver
        open={purpose !== null}
        name={name}
        subject={subjectOf(target)}
        request={
          destination === null
            ? target.actions.requestEncryption
            : target.actions.requestMoveEncryption
        }
        destination={destination}
        intro={purpose?.intro ?? null}
        encrypt={encrypt}
        isLostAccess={isLostAccess}
        onEncrypted={(version, level) =>
          onEncrypted({ version, level, hasMoved: destination !== null })
        }
        onClose={onClose}
      />
    </>
  );
}

/** The text of the notice about an encryption that was saved. */
export function useEncryptedNotice(): (encrypted: EncryptedStorageItem) => string {
  const { t } = useLocale();
  return ({ level, hasMoved }) =>
    hasMoved ? t('encryption.movedIn') : t('encryption.saved').replace('{0}', String(level));
}

function subjectOf({ item, itemId }: ExistingStorageItem): string {
  return `${item}:${itemId}`;
}
