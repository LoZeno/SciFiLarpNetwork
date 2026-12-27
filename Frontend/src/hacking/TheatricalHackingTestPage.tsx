import { useCallback, useRef, useState, type FormEvent } from 'react';
import { useLocale } from '../i18n/LocaleProvider';
import type { MessageKey } from '../i18n/messages';
import { defaultChallengeSettings, durationSeconds, requiredHits } from './challengeRules';
import { drawHiddenKeys } from './hiddenKeys';
import {
  TheatricalHackingSimulation,
  type HackingAttemptResult,
  type HackingChallengeView,
} from './TheatricalHackingSimulation';

interface DemoChallenge extends HackingChallengeView {
  readonly targetCharacter: string;
}

const defaultInputs = {
  difficulty: 5,
  effectiveLevel: 1,
  penaltyCharacterCount: 0,
  maxKeystrokesPerSecond: 3,
  ...defaultChallengeSettings,
};

type Inputs = typeof defaultInputs;

const inputFields: readonly {
  readonly name: keyof Inputs;
  readonly label: MessageKey;
  readonly minimum: number;
  readonly step?: number;
}[] = [
  { name: 'difficulty', label: 'hacking.difficulty', minimum: 1 },
  { name: 'effectiveLevel', label: 'hacking.attackerLevel', minimum: 1, step: 0.01 },
  { name: 'penaltyCharacterCount', label: 'gameSettings.penaltyCharacterCount', minimum: 0 },
  { name: 'maxKeystrokesPerSecond', label: 'gameSettings.maxKeystrokesPerSecond', minimum: 1 },
  { name: 'requiredHitsBase', label: 'gameSettings.requiredHitsBase', minimum: 0 },
  {
    name: 'requiredHitsPerDifficulty',
    label: 'gameSettings.requiredHitsPerDifficulty',
    minimum: 0,
  },
  { name: 'durationBaseSeconds', label: 'gameSettings.durationBaseSeconds', minimum: 0 },
  { name: 'durationSecondsPerLevel', label: 'gameSettings.durationSecondsPerLevel', minimum: 0 },
];

/** Why the inputs start no challenge, or `null` when they do. */
function inputProblem(inputs: Inputs): MessageKey | null {
  const areUsable = inputFields.every(({ name, minimum }) =>
    name === 'effectiveLevel'
      ? Number.isFinite(inputs[name])
      : Number.isInteger(inputs[name]) && inputs[name] >= minimum,
  );
  if (!areUsable) {
    return 'hacking.configurationError';
  }
  return inputs.effectiveLevel < 1 ? 'hacking.levelTooLow' : null;
}

function randomDemoChallengeId(): string {
  return Array.from(crypto.getRandomValues(new Uint32Array(4)), (value) => value.toString(16)).join(
    '-',
  );
}

function createChallenge(inputs: Inputs): DemoChallenge {
  const { target, penalties } = drawHiddenKeys(inputs.penaltyCharacterCount);
  return {
    id: randomDemoChallengeId(),
    secondsLeft: durationSeconds(inputs, inputs.effectiveLevel),
    requiredHits: requiredHits(inputs, inputs.difficulty),
    hits: 0,
    maxKeystrokesPerSecond: inputs.maxKeystrokesPerSecond,
    outcome: 'active',
    targetCharacter: target,
    penaltyCharacters: penalties,
  };
}

/** Plays one key by the rules of SPEC-26, and draws the characters of the next one. */
function afterKey(challenge: DemoChallenge, character: string): DemoChallenge {
  const hits = hitsAfterKey(challenge, character);
  const { target, penalties } = drawHiddenKeys(challenge.penaltyCharacters.length);
  return {
    ...challenge,
    hits,
    outcome: hits >= challenge.requiredHits ? 'succeeded' : 'active',
    targetCharacter: target,
    penaltyCharacters: penalties,
  };
}

function hitsAfterKey(
  { hits, targetCharacter, penaltyCharacters }: DemoChallenge,
  character: string,
): number {
  if (character === targetCharacter) {
    return hits + 1;
  }
  return penaltyCharacters.includes(character) ? Math.max(0, hits - 1) : hits;
}

/** A local simulation for testers. It never calls the backend and grants nothing. */
export function TheatricalHackingTestPage() {
  const { t } = useLocale();
  const challengeRef = useRef<DemoChallenge | null>(null);
  const [challenge, setChallenge] = useState<DemoChallenge | null>(null);
  const [inputs, setInputs] = useState(defaultInputs);
  const [configurationError, setConfigurationError] = useState<MessageKey | null>(null);

  const change = useCallback((next: DemoChallenge | null) => {
    challengeRef.current = next;
    setChallenge(next);
  }, []);

  function startSimulation(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const problem = inputProblem(inputs);
    setConfigurationError(problem);
    if (problem !== null) {
      change(null);
      return;
    }
    try {
      change(createChallenge(inputs));
    } catch {
      setConfigurationError('hacking.startError');
    }
  }

  const onAttempt = useCallback(
    async (challengeId: string, character: string): Promise<HackingAttemptResult> => {
      const current = challengeRef.current;
      if (current === null || current.id !== challengeId) {
        return { hits: 0, outcome: 'expired', penaltyCharacters: [] };
      }
      if (current.outcome !== 'active') {
        return current;
      }
      const next = afterKey(current, character);
      change(next);
      return next;
    },
    [change],
  );

  const onRequestHint = useCallback(async (challengeId: string): Promise<string> => {
    const current = challengeRef.current;
    if (current === null || current.id !== challengeId || current.outcome !== 'active') {
      throw new Error('There is no active demonstration challenge.');
    }

    return current.targetCharacter;
  }, []);

  const onExpired = useCallback(
    (challengeId: string) => {
      const current = challengeRef.current;
      if (current !== null && current.id === challengeId && current.outcome === 'active') {
        change({ ...current, outcome: 'expired' });
      }
    },
    [change],
  );

  return (
    <main className="hacking-test-page">
      <p className="hacking-demo-notice">{t('hacking.demoOnly')}</p>
      <form className="hacking-config" noValidate onSubmit={startSimulation}>
        {inputFields.map(({ name, label, minimum, step = 1 }) => (
          <label className="field" key={name}>
            <span>{t(label)}</span>
            <input
              type="number"
              min={minimum}
              step={step}
              value={Number.isNaN(inputs[name]) ? '' : inputs[name]}
              onChange={(event) => {
                const { valueAsNumber } = event.currentTarget;
                setInputs((current) => ({ ...current, [name]: valueAsNumber }));
              }}
            />
          </label>
        ))}
        <button className="button button-primary" type="submit">
          {t('hacking.start')}
        </button>
      </form>

      {configurationError !== null && (
        <p className="hacking-feedback" role="alert">
          {t(configurationError)}
        </p>
      )}
      {challenge !== null && (
        <TheatricalHackingSimulation
          challenge={challenge}
          onAttempt={onAttempt}
          onExpired={onExpired}
          demonstration={{ onRequestHint }}
        />
      )}
    </main>
  );
}
