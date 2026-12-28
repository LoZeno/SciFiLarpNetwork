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
import type { MessageKey } from '../i18n/messages';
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

/** Something else that leaving ends, such as a game: there is nothing to save, only to go on with or give up. */
export interface GivenUp {
  readonly question: MessageKey;
  readonly leave: MessageKey;
  readonly stay: MessageKey;
}

interface HeldGame {
  readonly words: GivenUp;
  readonly giveUp: () => void;
}

interface UnsavedText {
  readonly leave: Leave;
  readonly leaveGame: Leave;
  holdText(text: TypedText): () => void;
  holdGame(game: HeldGame): () => void;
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
 * Runs what would end a game in front of a page, after asking the player when one is running. The page stays, so its
 * typed text is not asked about.
 */
export function useLeaveGame(): Leave {
  return useUnsavedTextContext().leaveGame;
}

/**
 * Asks before anything loses the form's typed text, for as long as `isUnsaved`. While the form is saving it does not
 * ask, but waits for that save.
 */
export function useUnsavedText(isUnsaved: boolean, text: TypedText): void {
  const { holdText } = useUnsavedTextContext();
  const textRef = useRef(text);
  textRef.current = text;

  useEffect(
    () =>
      isUnsaved
        ? holdText({
            save: () => textRef.current.save(),
            isSaving: () => textRef.current.isSaving(),
          })
        : undefined,
    [holdText, isUnsaved],
  );
  useWarnBeforeUnload(isUnsaved);
}

/**
 * Asks before anything ends what the player is doing, for as long as `isRunning`, in the words given. The question goes
 * away by itself when that ends meanwhile, and the player stays. Unsaved text on the page behind is asked about next,
 * when that is lost too.
 * @param words Always the same object.
 * @param giveUp Runs when the player chooses to leave, before they do.
 */
export function useAskBeforeGivingUp(isRunning: boolean, words: GivenUp, giveUp: () => void): void {
  const { holdGame } = useUnsavedTextContext();
  const giveUpRef = useRef(giveUp);
  giveUpRef.current = giveUp;

  useEffect(
    () => (isRunning ? holdGame({ words, giveUp: () => giveUpRef.current() }) : undefined),
    [holdGame, isRunning, words],
  );
  useWarnBeforeUnload(isRunning);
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
  /** Whether the page stays, and its typed text with it. */
  readonly keepsText: boolean;
}

/** Holds back every way out of a form with unsaved text until the player has answered. */
export function UnsavedTextGuard({ children }: { readonly children: ReactNode }) {
  const heldText = useRef<TypedText | null>(null);
  /** Played in front of the page, so it is asked about before the text behind it. */
  const heldGame = useRef<HeldGame | null>(null);
  const [askedGame, setAskedGame] = useState<GivenUp | null>(null);
  const [asked, setAsked] = useState<Leaving | null>(null);
  const [saving, setSaving] = useState<'none' | 'byQuestion' | 'byForm'>('none');

  /** Read at the moment the player leaves: the form may be done before the screen has been drawn again. */
  const noteWhatIsHeld = useCallback(() => {
    setAskedGame(heldGame.current?.words ?? null);
    if (heldGame.current === null && heldText.current?.isSaving()) {
      setSaving((current) => (current === 'none' ? 'byForm' : current));
    }
  }, []);

  /** A `POP` is always the player's own Back or Forward, even to a page the application had once sent them to. */
  const blocker = useBlocker(({ nextLocation, historyAction }) => {
    const isForced = historyAction !== NavigationType.Pop && isSentOn(nextLocation.state);
    const isHeldBack = (heldGame.current ?? heldText.current) !== null && !isForced;
    if (isHeldBack) {
      noteWhatIsHeld();
    }
    return isHeldBack;
  });

  const holdText = useCallback((text: TypedText) => {
    heldText.current = text;
    return () => {
      if (heldText.current === text) {
        heldText.current = null;
      }
    };
  }, []);

  const holdGame = useCallback((game: HeldGame) => {
    heldGame.current = game;
    return () => {
      if (heldGame.current === game) {
        heldGame.current = null;
        stayRef.current();
      }
    };
  }, []);

  const askFirst = useCallback(
    (proceed: () => void, keepsText: boolean) => {
      noteWhatIsHeld();
      heldPageChange.current?.stay();
      setAsked({ proceed, stay: () => undefined, keepsText });
    },
    [noteWhatIsHeld],
  );

  const leave = useCallback<Leave>(
    (proceed) => {
      if ((heldGame.current ?? heldText.current) === null) {
        proceed();
      } else {
        askFirst(proceed, false);
      }
    },
    [askFirst],
  );

  const leaveGame = useCallback<Leave>(
    (proceed) => {
      if (heldGame.current === null) {
        proceed();
      } else {
        askFirst(proceed, true);
      }
    },
    [askFirst],
  );

  const [context] = useState<UnsavedText>(() => ({ leave, leaveGame, holdText, holdGame }));
  const pageChange: Leaving | null =
    blocker.state === 'blocked'
      ? { proceed: blocker.proceed, stay: blocker.reset, keepsText: false }
      : null;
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

  const stayRef = useRef(stay);
  stayRef.current = stay;

  function proceed() {
    setAsked(null);
    lastLeaving.current?.proceed();
  }

  function giveUpAndLeave() {
    heldGame.current?.giveUp();
    heldGame.current = null;
    if (heldText.current === null || lastLeaving.current?.keepsText) {
      proceed();
    } else {
      noteWhatIsHeld();
    }
  }

  function leaveText() {
    heldText.current = null;
    proceed();
  }

  async function saveAndLeave() {
    const isSaved = heldText.current === null || (await heldText.current.save());
    if (isSaved) {
      leaveText();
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
        open={isLeaving && askedGame === null && saving !== 'byForm'}
        saving={saving === 'byQuestion'}
        onSave={() => setSaving('byQuestion')}
        onDiscard={leaveText}
        onStay={stay}
      />
      <GivingUpQuestion
        words={isLeaving ? askedGame : null}
        onLeave={giveUpAndLeave}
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

function GivingUpQuestion({
  words,
  onLeave,
  onStay,
}: {
  /** `null` while nothing is asked. */
  readonly words: GivenUp | null;
  readonly onLeave: () => void;
  readonly onStay: () => void;
}) {
  const { t } = useLocale();
  return (
    <FrontLayer
      open={words !== null}
      size="question"
      label={words === null ? '' : t(words.question)}
      onDismiss={onStay}
    >
      {words !== null && (
        <StatusMessage kind="warning" word={t(words.question)}>
          <div className="form-buttons">
            <HudButton variant="main" onClick={onStay}>
              {t(words.stay)}
            </HudButton>
            <HudButton onClick={onLeave}>{t(words.leave)}</HudButton>
          </div>
        </StatusMessage>
      )}
    </FrontLayer>
  );
}
