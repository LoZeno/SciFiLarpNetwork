import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useRef,
  useState,
  type ReactNode,
} from 'react';
import { NavigationType, useBlocker } from 'react-router-dom';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { FrontLayer } from './FrontLayer';

/** Saves the typed text; `false` keeps the player on the form, which says why. */
type Save = () => Promise<boolean>;
type Leave = (proceed: () => void) => void;

interface TypedText {
  /** Joins a save that is still waiting for its answer. */
  readonly save: Save;
  /** Whether the form is already saving by itself, so that there is nothing left to ask. */
  readonly isSaving: () => boolean;
}

interface UnsavedText {
  readonly leave: Leave;
  hold(text: TypedText): () => void;
}

const UnsavedTextContext = createContext<UnsavedText | null>(null);

function useUnsavedTextContext(): UnsavedText {
  const unsaved = useContext(UnsavedTextContext);
  if (unsaved === null) {
    throw new Error('Forms need a signed-in frame around them.');
  }
  return unsaved;
}

const sentOn = 'sentOnWithoutAsking';

/**
 * The location state of a page change that the application forces, for example to sign-in when the session has
 * ended: it drops typed text without asking. Every other page change asks first, whether it replaces the page or not.
 */
export function withoutAsking<State extends object>(
  state?: State,
): State & { readonly [sentOn]: true } {
  return { ...(state as State), [sentOn]: true };
}

function isSentOn(state: unknown): boolean {
  return typeof state === 'object' && state !== null && sentOn in state;
}

/** Runs what would lose typed text, after asking the player when there is some that is not saved (SPEC-58). */
export function useLeave(): Leave {
  return useUnsavedTextContext().leave;
}

/**
 * Asks before anything loses the form's typed text, for as long as `isUnsaved`. While the form is saving it does not
 * ask, but waits for that save.
 */
export function useUnsavedText(isUnsaved: boolean, text: TypedText): void {
  const { hold } = useUnsavedTextContext();
  const textRef = useRef(text);
  textRef.current = text;

  useEffect(
    () =>
      isUnsaved
        ? hold({
            save: () => textRef.current.save(),
            isSaving: () => textRef.current.isSaving(),
          })
        : undefined,
    [hold, isUnsaved],
  );
  useWarnBeforeUnload(isUnsaved);
}

/**
 * Has the browser warn before the tab is closed or reloaded, for as long as `isUnsaved`, because that loses what the
 * page holds in memory. Browsers do not allow our text there (SPEC-58).
 */
export function useWarnBeforeUnload(isUnsaved: boolean): void {
  useEffect(() => {
    if (!isUnsaved) {
      return undefined;
    }
    const warnBeforeUnload = (event: BeforeUnloadEvent) => {
      event.preventDefault();
      event.returnValue = ''; // NOSONAR: Chromium before 119 shows its warning only when this deprecated flag is set.
    };
    window.addEventListener('beforeunload', warnBeforeUnload);
    return () => window.removeEventListener('beforeunload', warnBeforeUnload);
  }, [isUnsaved]);
}

interface Leaving {
  readonly proceed: () => void;
  readonly stay: () => void;
}

/** Holds back every way out of a form with unsaved text until the player has answered. */
export function UnsavedTextGuard({ children }: { readonly children: ReactNode }) {
  const held = useRef<TypedText | null>(null);
  const [asked, setAsked] = useState<Leaving | null>(null);
  const [saving, setSaving] = useState<'none' | 'byQuestion' | 'byForm'>('none');

  /** Read at the moment the player leaves: the form may be done before the screen has been drawn again. */
  const noteFormSave = useCallback(() => {
    if (held.current?.isSaving()) {
      setSaving((current) => (current === 'none' ? 'byForm' : current));
    }
  }, []);

  /** A `POP` is always the player's own Back or Forward, even to a page the application had once sent them to. */
  const blocker = useBlocker(({ nextLocation, historyAction }) => {
    const isForced = historyAction !== NavigationType.Pop && isSentOn(nextLocation.state);
    const isHeldBack = held.current !== null && !isForced;
    if (isHeldBack) {
      noteFormSave();
    }
    return isHeldBack;
  });

  const hold = useCallback((text: TypedText) => {
    held.current = text;
    return () => {
      if (held.current === text) {
        held.current = null;
      }
    };
  }, []);

  const leave = useCallback<Leave>(
    (proceed) => {
      if (held.current === null) {
        proceed();
      } else {
        noteFormSave();
        heldPageChange.current?.stay();
        setAsked({ proceed, stay: () => undefined });
      }
    },
    [noteFormSave],
  );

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
    held.current = null;
    setAsked(null);
    lastLeaving.current?.proceed();
  }

  async function saveAndLeave() {
    const isSaved = (await held.current?.save()) ?? true;
    if (isSaved) {
      proceed();
    } else {
      stay();
    }
  }

  const saveAndLeaveRef = useRef(saveAndLeave);
  saveAndLeaveRef.current = saveAndLeave;
  const isLeaving = leaving !== null;
  const isSaving = isLeaving && saving !== 'none';
  useEffect(() => {
    if (isSaving) {
      void saveAndLeaveRef.current();
    }
  }, [isSaving]);

  /** Only once the player has left or stays, so that the question does not show for a moment in between. */
  useEffect(() => {
    if (!isLeaving) {
      setSaving('none');
    }
  }, [isLeaving]);

  return (
    <UnsavedTextContext value={context}>
      {children}
      <UnsavedTextQuestion
        open={isLeaving && saving !== 'byForm'}
        saving={saving === 'byQuestion'}
        onSave={() => setSaving('byQuestion')}
        onDiscard={proceed}
        onStay={stay}
      />
    </UnsavedTextContext>
  );
}

function UnsavedTextQuestion({
  open,
  saving,
  onSave,
  onDiscard,
  onStay,
}: {
  readonly open: boolean;
  readonly saving: boolean;
  readonly onSave: () => void;
  readonly onDiscard: () => void;
  readonly onStay: () => void;
}) {
  const { t } = useLocale();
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
          <HudButton variant="main" disabled={saving} onClick={onSave}>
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
