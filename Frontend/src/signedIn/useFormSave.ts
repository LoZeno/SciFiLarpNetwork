import { useEffect, useRef, useState, type FormEvent } from 'react';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { useUnsavedText } from './unsavedText';

/**
 * Saves a form. Every refusal keeps the typed text; a save still waiting for its answer is joined, so the same text is
 * never sent twice. Leaving with unsaved text asks first, except **Cancel**, which already means not saving (SPEC-58).
 */
export function useFormSave<Saved>({
  send,
  hasChanges,
  isLostAccess,
  onSaved,
  isGone = () => false,
}: {
  readonly send: () => Promise<Saved>;
  readonly hasChanges: boolean;
  readonly isLostAccess: (code: string) => boolean;
  readonly onSaved: (saved: Saved) => void;
  /** Whether what was edited turned out removed, so no text is left to keep. */
  readonly isGone?: (saved: Saved) => boolean;
}) {
  const [saving, setSaving] = useState(false);
  const [finished, setFinished] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);
  const pendingSave = useRef<Promise<{ readonly saved: Saved } | null> | null>(null);
  const hasTriedToSave = useRef(false);
  const isMounted = useIsMounted();
  useUnsavedText(!finished && hasChanges, {
    save: saveBeforeLeaving,
    isSaving: () => pendingSave.current !== null,
  });

  async function sendOnce(): Promise<{ readonly saved: Saved } | null> {
    hasTriedToSave.current = true;
    setSaving(true);
    setFailure(null);
    try {
      const saved = await send();
      setSaving(false);
      return { saved };
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (!isLostAccess(code)) {
        setFailure(code);
        setSaving(false);
      }
      return null;
    }
  }

  function save() {
    pendingSave.current ??= sendOnce().finally(() => {
      pendingSave.current = null;
    });
    return pendingSave.current;
  }

  function finish(saved: Saved) {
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

    const answer = await save();
    if (answer !== null) {
      finish(answer.saved);
    }
  }

  /** The player goes on to what they chose, so the form stays as it is unless nothing is left of it. */
  async function saveBeforeLeaving(): Promise<boolean> {
    const answer = await save();
    if (answer !== null && isGone(answer.saved)) {
      finish(answer.saved);
    }
    return answer !== null;
  }

  /** @returns whether a save was tried: when its answer was lost, it may have changed what was edited. */
  function cancel(): boolean {
    setFinished(true);
    return hasTriedToSave.current;
  }

  return { saving, disabled: saving || finished, failure, submit, cancel };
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
