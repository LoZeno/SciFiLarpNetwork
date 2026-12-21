import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useRef,
  useState,
  type ReactNode,
} from 'react';
import { useBlocker } from 'react-router-dom';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { FrontLayer } from './FrontLayer';

/** Saves the typed text; `false` keeps the player on the form, which says why. */
type Save = () => Promise<boolean>;
type Leave = (proceed: () => void) => void;

interface UnsavedText {
  readonly leave: Leave;
  hold(save: Save): () => void;
}

const UnsavedTextContext = createContext<UnsavedText | null>(null);

function useUnsavedTextContext(): UnsavedText {
  const unsaved = useContext(UnsavedTextContext);
  if (unsaved === null) {
    throw new Error('Forms need a signed-in frame around them.');
  }
  return unsaved;
}

/** Runs what would lose typed text, after asking the player when there is some that is not saved (SPEC-58). */
export function useLeave(): Leave {
  return useUnsavedTextContext().leave;
}

/** Asks before anything loses the form's typed text, for as long as `isUnsaved`. */
export function useUnsavedText(isUnsaved: boolean, save: Save): void {
  const { hold } = useUnsavedTextContext();
  const saveRef = useRef(save);
  saveRef.current = save;

  useEffect(() => {
    if (!isUnsaved) {
      return undefined;
    }
    const release = hold(() => saveRef.current());
    const warnBeforeUnload = (event: BeforeUnloadEvent) => event.preventDefault();
    window.addEventListener('beforeunload', warnBeforeUnload);
    return () => {
      release();
      window.removeEventListener('beforeunload', warnBeforeUnload);
    };
  }, [hold, isUnsaved]);
}

interface Leaving {
  readonly proceed: () => void;
  readonly stay: () => void;
}

/** Holds back every way out of a form with unsaved text until the player has answered. */
export function UnsavedTextGuard({ children }: { readonly children: ReactNode }) {
  const heldSave = useRef<Save | null>(null);
  const [asked, setAsked] = useState<Leaving | null>(null);
  /** A `REPLACE` is the application sending the player on, for example to sign-in when the session has ended. */
  const blocker = useBlocker(
    ({ historyAction }) => heldSave.current !== null && historyAction !== 'REPLACE',
  );

  const hold = useCallback((save: Save) => {
    heldSave.current = save;
    return () => {
      if (heldSave.current === save) {
        heldSave.current = null;
      }
    };
  }, []);

  const leave = useCallback<Leave>((proceed) => {
    if (heldSave.current === null) {
      proceed();
    } else {
      heldPageChange.current?.stay();
      setAsked({ proceed, stay: () => undefined });
    }
  }, []);

  const [context] = useState<UnsavedText>(() => ({ leave, hold }));
  const pageChange: Leaving | null =
    blocker.state === 'blocked' ? { proceed: blocker.proceed, stay: blocker.reset } : null;
  const leaving = pageChange ?? asked;
  /** The player can choose another way out while the question is open or the text is being saved: the last one wins. */
  const heldPageChange = useRef(pageChange);
  heldPageChange.current = pageChange;
  const lastLeaving = useRef(leaving);
  lastLeaving.current = leaving;

  function stay() {
    setAsked(null);
    lastLeaving.current?.stay();
  }

  function proceed() {
    heldSave.current = null;
    setAsked(null);
    lastLeaving.current?.proceed();
  }

  async function save() {
    const isSaved = (await heldSave.current?.()) ?? true;
    if (isSaved) {
      proceed();
    } else {
      stay();
    }
  }

  return (
    <UnsavedTextContext value={context}>
      {children}
      <UnsavedTextQuestion
        open={leaving !== null}
        onSave={save}
        onDiscard={proceed}
        onStay={stay}
      />
    </UnsavedTextContext>
  );
}

function UnsavedTextQuestion({
  open,
  onSave,
  onDiscard,
  onStay,
}: {
  readonly open: boolean;
  readonly onSave: () => Promise<void>;
  readonly onDiscard: () => void;
  readonly onStay: () => void;
}) {
  const { t } = useLocale();
  const [saving, setSaving] = useState(false);

  async function save() {
    setSaving(true);
    await onSave();
    setSaving(false);
  }

  return (
    <FrontLayer
      open={open}
      size="question"
      label={t('unsaved.question')}
      onDismiss={() => {
        if (!saving) {
          onStay();
        }
      }}
    >
      <StatusMessage kind="warning" word={t('unsaved.question')}>
        <div className="form-buttons">
          <HudButton variant="main" disabled={saving} onClick={() => void save()}>
            {t('common.save')}
          </HudButton>
          <HudButton disabled={saving} onClick={onDiscard}>
            {t('unsaved.discard')}
          </HudButton>
          <HudButton disabled={saving} onClick={onStay}>
            {t('unsaved.stay')}
          </HudButton>
        </div>
      </StatusMessage>
    </FrontLayer>
  );
}
