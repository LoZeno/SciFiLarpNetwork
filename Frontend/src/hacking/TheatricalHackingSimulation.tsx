import { useRef, useState } from 'react';
import { useLocale } from '../i18n/LocaleProvider';
import { HackingKeypad } from './HackingKeypad';
import { HackingTerminal } from './HackingTerminal';
import { useCountdown } from './useCountdown';
import { useKeystrokeCap } from './useKeystrokeCap';

export type HackingOutcome = 'active' | 'succeeded' | 'expired';

export interface HackingChallengeView {
  readonly id: string;
  /** The seconds left when the challenge was read; the component counts down from there. */
  readonly secondsLeft: number;
  readonly requiredHits: number;
  readonly hits: number;
  readonly maxKeystrokesPerSecond: number;
  /** Any number of distinct characters. Only the demonstration shows them. */
  readonly penaltyCharacters: readonly string[];
  readonly outcome: HackingOutcome;
}

export interface HackingAttemptResult {
  readonly hits: number;
  readonly penaltyCharacters: readonly string[];
  readonly outcome: HackingOutcome;
}

interface HackingSimulationProps {
  readonly challenge: HackingChallengeView;
  /** Receives each accepted key in turn, never one that is faster than the cap. */
  readonly onAttempt: (challengeId: string, character: string) => Promise<HackingAttemptResult>;
  readonly onExpired: (challengeId: string) => void;
  /** Names what is hacked, in place of the general heading. */
  readonly heading?: string;
  /** A message about the game that is under way, such as a weak signal. */
  readonly notice?: string | null;
  /** The player wants to give up; without it the game has no such button. */
  readonly onGiveUp?: () => void;
  /** Shows the penalty characters and the hint, which only the demonstration page has. */
  readonly demonstration?: {
    readonly onRequestHint: (challengeId: string) => Promise<string>;
  };
}

/**
 * The theatrical hacking game (CROSSCUT-02, CROSSCUT-04). It shows a challenge and passes the keys on; whoever owns the
 * challenge decides what they do.
 */
export function TheatricalHackingSimulation(props: HackingSimulationProps) {
  const { t } = useLocale();
  const { id, penaltyCharacters } = props.challenge;
  const heading = props.heading ?? t('hacking.heading');
  return (
    <section className="hacking-simulation" aria-labelledby="hacking-heading">
      {areDistinctCharacters(penaltyCharacters) ? (
        <Challenge key={id} {...props} heading={heading} />
      ) : (
        <>
          <Heading>{heading}</Heading>
          <p className="hacking-feedback" role="alert">
            {t('errors.requestFailed')}
          </p>
        </>
      )}
    </section>
  );
}

/** A challenge that is already won when it starts, by a guarantee plug, has no game to show. */
function Challenge(props: HackingSimulationProps & { readonly heading: string }) {
  const [isWonAtOnce] = useState(props.challenge.outcome === 'succeeded');
  return isWonAtOnce ? (
    <>
      <Heading>{props.heading}</Heading>
      <AccessGranted />
    </>
  ) : (
    <HackingGame {...props} />
  );
}

function Heading({ children }: { readonly children: string }) {
  return <h2 id="hacking-heading">{children}</h2>;
}

function HackingGame({
  challenge,
  onAttempt,
  onExpired,
  heading,
  notice = null,
  onGiveUp,
  demonstration,
}: HackingSimulationProps & { readonly heading: string }) {
  const { t } = useLocale();
  const terminal = useRef<HTMLDivElement>(null);
  const { isTooFast, take } = useKeystrokeCap(challenge.maxKeystrokesPerSecond);
  const remainingSeconds = useCountdown(challenge.secondsLeft, challenge.outcome === 'active', () =>
    onExpired(challenge.id),
  );
  const [typedCount, setTypedCount] = useState(0);
  const [hint, setHint] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [feedback, setFeedback] = useState<string | null>(null);
  const queuedCharactersRef = useRef<string[]>([]);
  const drainingQueueRef = useRef(false);
  const isPlaying = challenge.outcome === 'active' && remainingSeconds > 0;

  async function submitCharacter(character: string) {
    if (!isPlaying || !take()) {
      return;
    }

    queuedCharactersRef.current.push(character);
    setTypedCount((count) => count + 1);
    if (drainingQueueRef.current) {
      return;
    }

    drainingQueueRef.current = true;
    setBusy(true);
    setFeedback(null);
    try {
      while (queuedCharactersRef.current.length > 0) {
        const nextCharacter = queuedCharactersRef.current.shift();
        if (nextCharacter === undefined) {
          continue;
        }

        const result = await onAttempt(challenge.id, nextCharacter);
        if (!isValidResult(result, challenge.requiredHits)) {
          throw new Error('The challenge returned an invalid progress update.');
        }

        setHint(null);
        if (result.outcome !== 'active') {
          queuedCharactersRef.current = [];
        }
      }
    } catch {
      queuedCharactersRef.current = [];
      setFeedback(t('hacking.attemptError'));
    } finally {
      drainingQueueRef.current = false;
      setBusy(false);
    }
  }

  async function requestHint(onRequestHint: (challengeId: string) => Promise<string>) {
    setBusy(true);
    setFeedback(null);
    try {
      const requestedHint = await onRequestHint(challenge.id);
      if (!isPrintableCharacter(requestedHint)) {
        throw new Error('The challenge returned an invalid hint.');
      }

      setHint(requestedHint.toUpperCase());
    } catch {
      setFeedback(t('hacking.hintError'));
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      <div className="hacking-heading-row">
        <Heading>{heading}</Heading>
        <p className="hacking-timer" aria-label={t('hacking.timeRemaining')}>
          {remainingSeconds}s
        </p>
      </div>

      <TimeWarning secondsAtStart={challenge.secondsLeft} secondsLeft={remainingSeconds} />

      <HackingTerminal
        ref={terminal}
        isActive={challenge.outcome === 'active'}
        isTooFast={isTooFast}
        prompt={t('hacking.focusPrompt')}
        typedCount={typedCount}
        onCharacter={(character) => void submitCharacter(character)}
      />

      <div className="hacking-progress">
        <progress
          aria-label={t('hacking.progressLabel')}
          max={challenge.requiredHits}
          value={challenge.hits}
        />
        <p className="hacking-hits" role="status">
          {t('hacking.hits')
            .replace('{0}', String(challenge.hits))
            .replace('{1}', String(challenge.requiredHits))}
        </p>
      </div>
      <p className="hacking-notice" role="status">
        {notice}
      </p>

      {demonstration !== undefined && (
        <PenaltyCharacters characters={challenge.penaltyCharacters} />
      )}

      {feedback !== null && (
        <p className="hacking-feedback" role="status" aria-live="polite">
          {feedback}
        </p>
      )}
      {challenge.outcome === 'succeeded' && <AccessGranted />}
      {challenge.outcome === 'expired' && (
        <p className="hacking-outcome" role="status">
          {t('hacking.expired')}
        </p>
      )}
      {demonstration !== undefined && hint !== null && (
        <p className="hacking-hint" role="status">
          {t('hacking.hintIs')} <strong>{hint}</strong>
        </p>
      )}

      <HackingKeypad
        isActive={isPlaying}
        onCharacter={(character) => void submitCharacter(character)}
      >
        {onGiveUp !== undefined && (
          <button
            className="button button-secondary"
            type="button"
            disabled={!isPlaying}
            onClick={() => {
              // The question that follows gives the focus back to what had it, and a player who stays goes on typing.
              terminal.current?.focus();
              onGiveUp();
            }}
          >
            {t('hacking.giveUp')}
          </button>
        )}
        {demonstration !== undefined && (
          <button
            className="button button-secondary"
            type="button"
            disabled={!isPlaying || busy}
            onClick={() => void requestHint(demonstration.onRequestHint)}
          >
            {t('hacking.requestHint')}
          </button>
        )}
      </HackingKeypad>
    </>
  );
}

const warningSeconds = [10, 30];

/** Tells screen readers that the time runs out; the timer itself changes too often to be read out. */
function TimeWarning({
  secondsAtStart,
  secondsLeft,
}: {
  readonly secondsAtStart: number;
  readonly secondsLeft: number;
}) {
  const { t } = useLocale();
  const [atStart] = useState(secondsAtStart);
  const passed = warningSeconds.find((seconds) => secondsLeft <= seconds && seconds < atStart);
  const warning =
    passed === undefined ? null : t('hacking.secondsLeft').replace('{0}', String(passed));
  return (
    <p className="visually-hidden" role="status">
      {secondsLeft === 0 ? t('hacking.timeOver') : warning}
    </p>
  );
}

function AccessGranted() {
  const { t } = useLocale();
  return (
    <p className="hacking-outcome" role="status">
      {t('hacking.complete')}
    </p>
  );
}

function PenaltyCharacters({ characters }: { readonly characters: readonly string[] }) {
  const { t } = useLocale();
  return characters.length === 0 ? null : (
    <div className="hacking-penalties" role="group" aria-label={t('hacking.penaltyCharacters')}>
      <p>{t('hacking.penaltyDescription')}</p>
      <div className="hacking-penalty-keys">
        {characters.map((character) => (
          <span
            className="hacking-penalty-key"
            key={character}
            aria-label={t('hacking.penaltyKey').replace('{0}', character)}
          >
            {character}
          </span>
        ))}
      </div>
    </div>
  );
}

function isValidResult(result: HackingAttemptResult, requiredHits: number): boolean {
  return (
    Number.isInteger(result.hits) &&
    result.hits >= 0 &&
    result.hits <= requiredHits &&
    Array.isArray(result.penaltyCharacters) &&
    areDistinctCharacters(result.penaltyCharacters) &&
    ['active', 'succeeded', 'expired'].includes(result.outcome)
  );
}

function areDistinctCharacters(characters: readonly string[]): boolean {
  return new Set(characters).size === characters.length && characters.every(isPrintableCharacter);
}

function isPrintableCharacter(key: string): boolean {
  return /^[\p{L}\p{N}\p{P}\p{S}]$/u.test(key);
}
