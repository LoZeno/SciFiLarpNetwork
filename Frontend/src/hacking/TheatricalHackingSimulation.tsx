import { useEffect, useRef, useState } from 'react';
import { useLocale } from '../i18n/LocaleProvider';
import { HackingKeypad } from './HackingKeypad';
import { HackingTerminal } from './HackingTerminal';

export type HackingOutcome = 'active' | 'succeeded' | 'expired';

export interface HackingChallengeView {
  readonly id: string;
  readonly deadline: number;
  readonly requiredHits: number;
  readonly hits: number;
  readonly penaltyCharacters: readonly string[];
  readonly outcome: HackingOutcome;
}

export interface HackingAttemptResult {
  readonly hits: number;
  readonly penaltyCharacters: readonly string[];
  readonly outcome: HackingOutcome;
}

function isPrintableCodeKey(key: string): boolean {
  return /^[a-z0-9]$/i.test(key);
}

export function TheatricalHackingSimulation({
  challenge,
  onAttempt,
  onRequestHint,
  onExpired,
  showTestOnlyFeatures = false,
}: {
  readonly challenge: HackingChallengeView;
  readonly onAttempt: (challengeId: string, character: string) => Promise<HackingAttemptResult>;
  readonly onRequestHint: (challengeId: string) => Promise<string>;
  readonly onExpired: (challengeId: string) => void;
  readonly showTestOnlyFeatures?: boolean;
}) {
  const { t } = useLocale();
  const [remainingSeconds, setRemainingSeconds] = useState(() =>
    Math.max(0, Math.ceil((challenge.deadline - Date.now()) / 1000)),
  );
  const [typedCount, setTypedCount] = useState(0);
  const [penaltyCharacters, setPenaltyCharacters] = useState(challenge.penaltyCharacters);
  const [hint, setHint] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [feedback, setFeedback] = useState<string | null>(null);
  const queuedCharactersRef = useRef<string[]>([]);
  const drainingQueueRef = useRef(false);
  const expiredRef = useRef<string | null>(null);

  useEffect(() => {
    setPenaltyCharacters(challenge.penaltyCharacters);
  }, [challenge.id, challenge.penaltyCharacters]);

  useEffect(() => {
    if (challenge.outcome !== 'active') {
      return;
    }

    const timer = window.setInterval(() => {
      const remaining = Math.max(0, Math.ceil((challenge.deadline - Date.now()) / 1000));
      setRemainingSeconds(remaining);
      if (remaining === 0 && expiredRef.current !== challenge.id) {
        expiredRef.current = challenge.id;
        onExpired(challenge.id);
      }
    }, 500);

    return () => window.clearInterval(timer);
  }, [challenge.deadline, challenge.id, challenge.outcome, onExpired]);

  async function submitCharacter(character: string) {
    if (challenge.outcome !== 'active' || remainingSeconds === 0) {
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
      let previousHits = challenge.hits;
      while (queuedCharactersRef.current.length > 0) {
        const nextCharacter = queuedCharactersRef.current.shift();
        if (nextCharacter === undefined) {
          continue;
        }

        const result = await onAttempt(challenge.id, nextCharacter);
        if (
          !Number.isInteger(result.hits) ||
          result.hits < 0 ||
          result.hits > challenge.requiredHits ||
          !Array.isArray(result.penaltyCharacters) ||
          result.penaltyCharacters.length !== 4 ||
          new Set(result.penaltyCharacters).size !== 4 ||
          result.penaltyCharacters.some((key) => !isPrintableCodeKey(key)) ||
          !['active', 'succeeded', 'expired'].includes(result.outcome)
        ) {
          throw new Error('The challenge returned an invalid progress update.');
        }

        setPenaltyCharacters(result.penaltyCharacters);
        if (result.hits !== previousHits) {
          setHint(null);
        }
        previousHits = result.hits;
        setFeedback(result.outcome === 'succeeded' ? t('hacking.success') : t('hacking.progress'));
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

  async function requestHint() {
    if (challenge.outcome !== 'active' || remainingSeconds === 0 || busy) {
      return;
    }

    setBusy(true);
    setFeedback(null);
    try {
      const requestedHint = await onRequestHint(challenge.id);
      if (!isPrintableCodeKey(requestedHint)) {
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
    <section className="hacking-simulation" aria-labelledby="hacking-heading">
      <div className="hacking-heading-row">
        <h2 id="hacking-heading">{t('hacking.heading')}</h2>
        <p className="hacking-timer" aria-label={t('hacking.timeRemaining')}>
          {remainingSeconds}s
        </p>
      </div>

      <HackingTerminal
        key={challenge.id}
        isActive={challenge.outcome === 'active'}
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
      </div>

      {showTestOnlyFeatures && (
        <div className="hacking-penalties" role="group" aria-label={t('hacking.penaltyCharacters')}>
          <p>{t('hacking.penaltyDescription')}</p>
          <div className="hacking-penalty-keys">
            {penaltyCharacters.map((character) => (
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
      )}

      {feedback !== null && (
        <p className="hacking-feedback" role="status" aria-live="polite">
          {feedback}
        </p>
      )}
      {challenge.outcome === 'succeeded' && (
        <p className="hacking-outcome" role="status">
          {t('hacking.complete')}
        </p>
      )}
      {challenge.outcome === 'expired' && (
        <p className="hacking-outcome" role="status">
          {t('hacking.expired')}
        </p>
      )}
      {showTestOnlyFeatures && hint !== null && (
        <p className="hacking-hint" role="status">
          {t('hacking.hintIs')} <strong>{hint}</strong>
        </p>
      )}

      <HackingKeypad
        isActive={challenge.outcome === 'active' && remainingSeconds > 0}
        disabled={busy}
        onCharacter={(character) => void submitCharacter(character)}
      >
        {showTestOnlyFeatures && (
          <button
            className="button button-secondary"
            type="button"
            disabled={challenge.outcome !== 'active' || remainingSeconds === 0 || busy}
            onClick={() => void requestHint()}
          >
            {t('hacking.requestHint')}
          </button>
        )}
      </HackingKeypad>
    </section>
  );
}
