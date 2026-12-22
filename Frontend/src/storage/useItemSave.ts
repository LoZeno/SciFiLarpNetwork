import { useEffect, useRef, useState, type FormEvent } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { useUnsavedText } from '../signedIn/unsavedText';
import {
  alreadyRemoved,
  saveItem,
  type SavedStorageItem,
  type StorageItemValues,
  type StorageTarget,
} from './storageCommands';

export type SaveResult = SavedStorageItem | typeof alreadyRemoved;

/**
 * Saves a folder or file form. Every refusal keeps the typed text; a save still waiting for its answer is joined, so the
 * same text is never sent twice. Leaving with unsaved text asks first, except **Cancel**, which already means not
 * saving (SPEC-58).
 */
export function useItemSave({
  target,
  parentFolderId,
  values,
  hasChanges,
  requests,
  isLostAccess,
  onSaved,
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
  const [saving, setSaving] = useState(false);
  const [finished, setFinished] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);
  const pendingSave = useRef<Promise<SaveResult | null> | null>(null);
  const hasTriedToSave = useRef(false);
  const isMounted = useIsMounted();
  useUnsavedText(!finished && hasChanges, {
    save: saveBeforeLeaving,
    isSaving: () => pendingSave.current !== null,
  });

  async function send(): Promise<SaveResult | null> {
    hasTriedToSave.current = true;
    setSaving(true);
    setFailure(null);
    try {
      const placed = current.state === 'new' ? { ...current, parentFolderId } : current;
      const saved = await saveItem(requests, placed, values, setCurrent);
      setSaving(false);
      return saved;
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (!isLostAccess(code)) {
        setFailure(code);
        setSaving(false);
      }
      return null;
    }
  }

  function save(): Promise<SaveResult | null> {
    pendingSave.current ??= send().finally(() => {
      pendingSave.current = null;
    });
    return pendingSave.current;
  }

  function finish(saved: SaveResult) {
    if (isMounted.current) {
      setFinished(true);
      onSaved(saved);
    }
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (saving || finished) {
      return;
    }

    const saved = await save();
    if (saved !== null) {
      finish(saved);
    }
  }

  /** An item that turns out removed leaves no text to keep, so the player goes on to what they chose. */
  async function saveBeforeLeaving(): Promise<boolean> {
    const saved = await save();
    if (saved === alreadyRemoved) {
      finish(saved);
    }
    return saved !== null;
  }

  /** @returns whether a save was tried: when its answer was lost, it may have changed the item. */
  function cancel(): boolean {
    setFinished(true);
    return hasTriedToSave.current;
  }

  return { current, saving, disabled: saving || finished, failure, submit, cancel };
}

function useIsMounted() {
  const isMounted = useRef(false);
  useEffect(() => {
    isMounted.current = true;
    return () => {
      isMounted.current = false;
    };
  }, []);
  return isMounted;
}
