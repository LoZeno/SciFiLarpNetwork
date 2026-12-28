import { act, cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import {
  TheatricalHackingSimulation,
  type HackingAttemptResult,
  type HackingChallengeView,
} from '../../src/hacking/TheatricalHackingSimulation';

type OnAttempt = (id: string, key: string) => Promise<HackingAttemptResult>;

const attemptError = 'The challenge could not process that input. Try again.';
const tooFast = { en: 'Input too fast', it: 'Digitazione troppo veloce' } as const;

function createChallenge(overrides: Partial<HackingChallengeView> = {}): HackingChallengeView {
  return {
    id: 'demo-challenge',
    secondsLeft: 60,
    requiredHits: 2,
    hits: 0,
    maxKeystrokesPerSecond: 3,
    penaltyCharacters: [],
    outcome: 'active',
    ...overrides,
  };
}

function attemptsAnswering(result: Partial<HackingAttemptResult> = {}) {
  return vi.fn<OnAttempt>(async () => ({
    hits: 0,
    outcome: 'active',
    penaltyCharacters: [],
    ...result,
  }));
}

function renderSimulation({
  challenge,
  onAttempt = attemptsAnswering(),
  onRequestHint,
  onExpired = vi.fn(),
}: {
  readonly challenge?: Partial<HackingChallengeView>;
  readonly onAttempt?: OnAttempt;
  readonly onRequestHint?: (id: string) => Promise<string>;
  readonly onExpired?: (id: string) => void;
} = {}) {
  render(
    <LocaleProvider>
      <TheatricalHackingSimulation
        challenge={createChallenge(challenge)}
        onAttempt={onAttempt}
        onExpired={onExpired}
        {...(onRequestHint === undefined ? {} : { demonstration: { onRequestHint } })}
      />
    </LocaleProvider>,
  );
}

function terminal(name = 'Fictional terminal display') {
  return screen.getByRole('group', { name });
}

function type(keys: string) {
  for (const key of keys) {
    fireEvent.keyDown(terminal(), { key });
  }
}

async function pass(ms: number) {
  await act(() => vi.advanceTimersByTimeAsync(ms));
}

function keysOf(onAttempt: ReturnType<typeof attemptsAnswering>) {
  return onAttempt.mock.calls.map(([, key]) => key).join('');
}

function shownCode() {
  return document.querySelector('.hacking-code')?.textContent?.length;
}

describe('theatrical hacking simulation control', () => {
  beforeEach(() => {
    window.localStorage.clear();
    vi.useFakeTimers();
  });

  afterEach(() => {
    cleanup();
    vi.useRealTimers();
  });

  it('surfaces an attempt failure without reporting success', async () => {
    renderSimulation({
      onAttempt: async () => {
        throw new Error('Local simulation failure.');
      },
    });
    type('Q');
    await pass(0);

    expect(screen.queryByText(attemptError)).not.toBeNull();
  });

  it('surfaces a hint failure without reporting success', async () => {
    renderSimulation({
      onRequestHint: async () => {
        throw new Error('Local hint failure.');
      },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Request a hint' }));
    await pass(0);

    expect(screen.queryByText('A hint is not available for this simulation.')).not.toBeNull();
  });

  it('clears the hint after an accepted key', async () => {
    renderSimulation({ onRequestHint: async () => 'Q' });
    fireEvent.click(screen.getByRole('button', { name: 'Request a hint' }));
    await pass(0);
    type('A');
    await pass(0);

    expect(screen.queryByText(/The challenge character is/)).toBeNull();
  });

  it('is absent of penalties and hints without a demonstration', () => {
    renderSimulation({ challenge: { penaltyCharacters: ['A', 'B'] } });

    expect([
      screen.queryByRole('group', { name: 'Penalty characters' }),
      screen.queryByRole('button', { name: 'Request a hint' }),
    ]).toEqual([null, null]);
  });

  it('prevents Firefox quick-find from opening for apostrophe input', () => {
    renderSimulation();

    expect(fireEvent.keyDown(terminal(), { key: "'" })).toBe(false);
  });

  it('keeps the focus on the terminal after an apostrophe', () => {
    renderSimulation();
    type("'");

    expect(document.activeElement).toBe(terminal());
  });

  it('scrolls the code viewport as characters are revealed', () => {
    renderSimulation();
    const viewport = document.querySelector('.hacking-code-viewport')!;
    Object.defineProperty(viewport, 'scrollHeight', { configurable: true, value: 640 });
    type('Q');

    expect(viewport.scrollTop).toBe(640);
  });

  describe('outcome', () => {
    it('shows a challenge that is won at once without a game', () => {
      renderSimulation({ challenge: { outcome: 'succeeded' } });

      expect([
        screen.getByRole('status').textContent,
        screen.queryByRole('group'),
        screen.queryByRole('progressbar'),
        screen.queryByRole('button'),
      ]).toEqual(['ACCESS GRANTED', null, null, null]);
    });

    it('takes no key after the challenge has expired', () => {
      const onAttempt = attemptsAnswering();
      renderSimulation({ challenge: { outcome: 'expired' }, onAttempt });
      type('Q');

      expect(onAttempt).not.toHaveBeenCalled();
    });
  });

  describe('penalty characters', () => {
    const many = [...'ABCDEFGHJKLMNPQRSTUVWXYZ2345678'];

    it.each([
      ['none', []],
      ['one', ['A']],
      ['many', many],
    ])('accepts a result with %s', async (_, penaltyCharacters) => {
      renderSimulation({
        challenge: { penaltyCharacters },
        onAttempt: attemptsAnswering({ penaltyCharacters }),
      });
      type('Q');
      await pass(0);

      expect(screen.queryByText(attemptError)).toBeNull();
    });

    it.each([
      ['repeated', ['A', 'A']],
      ['non-printable', ['\u0007']],
      ['longer', ['AB']],
    ])('rejects a result with a %s character', async (_, penaltyCharacters) => {
      renderSimulation({ onAttempt: attemptsAnswering({ penaltyCharacters }) });
      type('Q');
      await pass(0);

      expect(screen.queryByText(attemptError)).not.toBeNull();
    });

    it.each([
      ['repeated', ['A', 'A']],
      ['non-printable', ['\u0007']],
    ])('shows no game for a challenge with a %s character', (_, penaltyCharacters) => {
      renderSimulation({ challenge: { penaltyCharacters } });

      expect([
        screen.getByRole('alert').textContent,
        screen.queryByRole('group', { name: 'Fictional terminal display' }),
      ]).toEqual(['The request could not be completed.', null]);
    });
  });

  describe('keystroke cap', () => {
    it('passes on no more keys in a second than the cap', async () => {
      const onAttempt = attemptsAnswering();
      renderSimulation({ onAttempt });
      type('ABCDE');
      await pass(0);

      expect(keysOf(onAttempt)).toBe('ABC');
    });

    it('does not advance the code for a dropped key', () => {
      renderSimulation();
      type('ABCDE');

      expect(shownCode()).toBe(3);
    });

    it('takes keys again after a second', async () => {
      const onAttempt = attemptsAnswering();
      renderSimulation({ onAttempt });
      type('ABCD');
      await pass(1_000);
      type('E');
      await pass(0);

      expect(keysOf(onAttempt)).toBe('ABCE');
    });

    it('limits the keypad in the same way', async () => {
      const onAttempt = attemptsAnswering();
      renderSimulation({ onAttempt });
      fireEvent.click(screen.getByRole('button', { name: 'Show accessible keypad' }));
      for (const key of 'ABCDE') {
        fireEvent.click(screen.getByRole('button', { name: `Enter character ${key}` }));
      }
      await pass(0);

      expect(keysOf(onAttempt)).toBe('ABC');
    });

    it('counts Enter held on a keypad button once', () => {
      renderSimulation();
      fireEvent.click(screen.getByRole('button', { name: 'Show accessible keypad' }));
      const key = screen.getByRole('button', { name: 'Enter character A' });

      expect(fireEvent.keyDown(key, { key: 'Enter', repeat: true })).toBe(false);
    });

    it.each(['en', 'it'] as const)('announces in %s that keys are dropped', (locale) => {
      window.localStorage.setItem('scifi-larp-network.locale', locale);
      renderSimulation();
      const name = locale === 'en' ? undefined : 'Schermata del terminale fittizio';
      for (const key of 'ABCD') {
        fireEvent.keyDown(terminal(name), { key });
      }

      expect(screen.getByText(tooFast[locale]).getAttribute('role')).toBe('status');
    });

    it('takes the cue away once no key is dropped any more', async () => {
      renderSimulation();
      type('ABCD');
      await pass(1_000);

      expect(screen.queryByText(tooFast.en)).toBeNull();
    });

    it('shows neither the cue nor an error for progress that comes late', async () => {
      renderSimulation({
        onAttempt: () => new Promise<HackingAttemptResult>(() => undefined),
      });
      type('A');
      await pass(5_000);
      type('B');

      expect([screen.queryByText(tooFast.en), screen.queryByText(attemptError)]).toEqual([
        null,
        null,
      ]);
    });
  });

  describe('time', () => {
    it.each([
      ['ahead of', '2030-01-01T00:00:00Z'],
      ['behind', '2020-01-01T00:00:00Z'],
    ])('does not mind a device clock %s the server', async (_, deviceTime) => {
      renderSimulation({ challenge: { secondsLeft: 92 } });
      vi.setSystemTime(new Date(deviceTime));
      await pass(2_000);

      expect(screen.getByLabelText('Time remaining').textContent).toBe('90s');
    });

    it('counts down again from newer seconds of the server', async () => {
      const simulation = (secondsLeft: number) => (
        <LocaleProvider>
          <TheatricalHackingSimulation
            challenge={createChallenge({ secondsLeft })}
            onAttempt={attemptsAnswering()}
            onExpired={vi.fn()}
          />
        </LocaleProvider>
      );
      const { rerender } = render(simulation(60));
      await pass(10_000);
      rerender(simulation(40));
      await pass(1_000);

      expect(screen.getByLabelText('Time remaining').textContent).toBe('39s');
    });

    it('never ends later because of newer seconds of the server', async () => {
      const simulation = (secondsLeft: number) => (
        <LocaleProvider>
          <TheatricalHackingSimulation
            challenge={createChallenge({ secondsLeft })}
            onAttempt={attemptsAnswering()}
            onExpired={vi.fn()}
          />
        </LocaleProvider>
      );
      const { rerender } = render(simulation(60));
      await pass(10_000);
      rerender(simulation(55));
      await pass(1_000);

      expect(screen.getByLabelText('Time remaining').textContent).toBe('49s');
    });

    it('tells the owner of the challenge once that the time is over', async () => {
      const onExpired = vi.fn();
      renderSimulation({ challenge: { secondsLeft: 2 }, onExpired });
      await pass(5_000);

      expect(onExpired.mock.calls).toEqual([['demo-challenge']]);
    });

    it('takes no key once the time is over', async () => {
      const onAttempt = attemptsAnswering();
      renderSimulation({ challenge: { secondsLeft: 2 }, onAttempt });
      await pass(2_000);
      type('Q');

      expect(onAttempt).not.toHaveBeenCalled();
    });
  });
});
