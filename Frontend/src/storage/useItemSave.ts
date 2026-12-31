import { useState } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import { useFormSave } from '../signedIn/useFormSave';
import {
  alreadyRemoved,
  saveItem,
  type SavedStorageItem,
  type StorageItemValues,
  type StorageTarget,
} from './storageCommands';

export type SaveResult = SavedStorageItem | typeof alreadyRemoved;

/** Saves a folder or file form. */
export function useItemSave({
  target,
  parentFolderId,
  values,
  requests,
  ...form
}: {
  readonly target: StorageTarget;
  /** Where a new item goes, as chosen now; `null` for the top of the Storage. */
  readonly parentFolderId: string | null;
  readonly values: StorageItemValues;
  readonly hasChanges: boolean;
  readonly requests: ClientRequests;
  readonly isLostAccess: (code: string) => boolean;
  readonly onSaved: (saved: SaveResult) => void;
}) {
  const [current, setCurrent] = useState(target);
  const save = useFormSave<SaveResult>({
    ...form,
    send: () =>
      saveItem(
        requests,
        current.state === 'new' ? { ...current, parentFolderId } : current,
        values,
        setCurrent,
      ),
    isGone: (saved) => saved === alreadyRemoved,
  });
  return { ...save, current };
}
