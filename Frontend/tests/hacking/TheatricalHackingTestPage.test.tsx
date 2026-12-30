import { act, cleanup, fireEvent, render, screen, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AppRouter } from '../../src/app/AppRouter';
import { TheatricalHackingTestPage } from '../../src/hacking/TheatricalHackingTestPage';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';

const labels = {
  difficulty: 'Challenge difficulty (from 1)',
  level: 'Effective hacking level (from 1, decimals allowed)',
  penalties: 'Penalty characters',
  cap: 'Keystroke cap (keys per second)',
  hitsBase: 'Hits base',
  hitsPerDifficulty: 'Hits per difficulty level',
  durationBase: 'Duration base (seconds)',
  durationPerLevel: 'Duration per hacking level (seconds)',
} as const;

type Inputs = Partial<Record<keyof typeof labels, string>>;

function renderTestPage() {
  return render(
    <LocaleProvider>
      <TheatricalHackingTestPage />
    </LocaleProvider>,
  );
}

function start(inputs: Inputs = {}) {
  renderTestPage();
  for (const [name, value] of Object.entries(inputs)) {
    fireEvent.change(field(name as keyof typeof labels), { target: { value } });
  }
  fireEvent.click(screen.getByRole('button', { name: 'Start hacking simulation' }));
}

function field(name: keyof typeof labels) {
  return screen.getByRole<HTMLInputElement>('spinbutton', { name: labels[name] });
}

function terminal() {
  return screen.getByRole('group', { name: 'Fictional terminal display' });
}

function progress() {
  return screen.getByRole<HTMLProgressElement>('progressbar', { name: 'Access progress' });
}

function penaltyKeys() {
  const group = screen.queryByRole('group', { name: 'Penalty characters' });
  return group === null
    ? []
    : within(group)
        .getAllByText(/^[A-Z0-9]$/)
        .map((element) => element.textContent);
}

/** Lets a second pass, so that the cap takes the next key. */
async function pass(ms = 1_000) {
  await act(() => vi.advanceTimersByTimeAsync(ms));
}

async function hint() {
  fireEvent.click(screen.getByRole('button', { name: 'Request a hint' }));
  await pass();
  return screen
    .getByText(/The challenge character is/)
    .textContent.trim()
    .at(-1)!;
}

async function type(key: string) {
  fireEvent.keyDown(terminal(), { key });
  await pass();
}

async function hit() {
  await type(await hint());
}

/** A key that is neither the target nor a penalty character: the alphabet has no 0. */
const ordinaryKey = '0';

describe('theatrical hacking test page', () => {
  beforeEach(() => {
    window.localStorage.clear();
    vi.useFakeTimers();
  });

  afterEach(() => {
    cleanup();
    vi.useRealTimers();
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  it('has its own address, outside the application shell', async () => {
    vi.useRealTimers();
    render(
      <LocaleProvider>
        <MemoryRouter initialEntries={['/theatrical-hacking-test']}>
          <AppRouter />
        </MemoryRouter>
      </LocaleProvider>,
    );
    await screen.findByText(/Local test page only/);

    expect(document.querySelector('.application-shell')).toBeNull();
  });

  it('starts with the default values', () => {
    renderTestPage();
    const names = Object.keys(labels) as (keyof typeof labels)[];

    expect(Object.fromEntries(names.map((name) => [name, field(name).value]))).toEqual({
      difficulty: '5',
      level: '1',
      penalties: '0',
      cap: '3',
      hitsBase: '4',
      hitsPerDifficulty: '1',
      durationBase: '44',
      durationPerLevel: '12',
    });
  });

  it('never calls the backend', async () => {
    const request = vi.fn<typeof fetch>();
    vi.stubGlobal('fetch', request);
    start();
    await hit();

    expect(request).not.toHaveBeenCalled();
  });

  it('focuses the terminal when a simulation starts', () => {
    start();

    expect(document.activeElement).toBe(terminal());
  });

  it.each([
    [{ difficulty: '8', level: '1.5' }, 12, '62s'],
    [{ difficulty: '1000', level: '1000' }, 1004, '3600s'],
    [
      {
        difficulty: '2',
        level: '2',
        hitsBase: '1',
        hitsPerDifficulty: '3',
        durationBase: '10',
        durationPerLevel: '5',
      },
      7,
      '20s',
    ],
  ])('works out the hits and the time of %o', (inputs, hits, time) => {
    start(inputs);

    expect([progress().max, screen.getByLabelText('Time remaining').textContent]).toEqual([
      hits,
      time,
    ]);
  });

  it.each([
    ['en', 'Start hacking simulation', 'The hacking level must be at least 1.'],
    ['it', 'Avvia la simulazione di hacking', 'Il livello di hacking deve essere almeno 1.'],
  ])('says in %s that a level below 1 cannot start', (locale, startButton, text) => {
    window.localStorage.setItem('scifi-larp-network.locale', locale);
    renderTestPage();
    fireEvent.change(screen.getAllByRole('spinbutton')[1]!, { target: { value: '0.99' } });
    fireEvent.click(screen.getByRole('button', { name: startButton }));

    expect([screen.getByRole('alert').textContent, screen.queryByRole('progressbar')]).toEqual([
      text,
      null,
    ]);
  });

  it.each([
    { difficulty: '0' },
    { difficulty: '1.5' },
    { penalties: '-1' },
    { cap: '0' },
    { level: '' },
    { hitsBase: '' },
  ])('starts nothing with %o', (inputs) => {
    start(inputs);

    expect([
      screen.getByRole('alert').textContent.startsWith('Check the values'),
      screen.queryByRole('progressbar'),
    ]).toEqual([true, null]);
  });

  it('advances for the target character', async () => {
    start();
    await hit();

    expect(progress().value).toBe(1);
  });

  it('does not advance for an ordinary character', async () => {
    start();
    await type(ordinaryKey);

    expect(progress().value).toBe(0);
  });

  it('goes back for a penalty character', async () => {
    start({ penalties: '1' });
    await hit();
    await type(penaltyKeys()[0]!);

    expect(progress().value).toBe(0);
  });

  it('never goes below zero', async () => {
    start({ penalties: '1' });
    await type(penaltyKeys()[0]!);

    expect(progress().value).toBe(0);
  });

  it('is won with the last hit', async () => {
    start({ difficulty: '1', hitsBase: '1' });
    await hit();
    await hit();

    expect(screen.queryByText('ACCESS GRANTED')).not.toBeNull();
  });

  it('can be played with the keypad', async () => {
    start();
    const target = await hint();
    fireEvent.click(screen.getByRole('button', { name: 'Show accessible keypad' }));
    fireEvent.click(screen.getByRole('button', { name: `Enter character ${target}` }));
    await pass();

    expect(progress().value).toBe(1);
  });

  it.each([
    ['0', 0],
    ['1', 1],
    ['7', 7],
    ['1000', 31],
  ])('draws distinct penalty characters for a count of %s', (penalties, count) => {
    start({ penalties });

    expect([penaltyKeys().length, new Set(penaltyKeys()).size]).toEqual([count, count]);
  });

  it('draws new characters after every key, also an ordinary one', async () => {
    let next = 0;
    vi.spyOn(crypto, 'getRandomValues').mockImplementation((values) => {
      (values as unknown as Uint32Array).fill(next++);
      return values;
    });
    start({ penalties: '2' });
    const before = { target: await hint(), penalties: penaltyKeys() };
    await type(ordinaryKey);
    const after = { target: await hint(), penalties: penaltyKeys() };

    expect({
      sameTarget: after.target === before.target,
      samePenalties: after.penalties.join() === before.penalties.join(),
    }).toEqual({ sameTarget: false, samePenalties: false });
  });

  it('clears the hint after an ordinary key', async () => {
    start();
    await hint();
    await type(ordinaryKey);

    expect(screen.queryByText(/The challenge character is/)).toBeNull();
  });

  it('moves the code on with keys faster than the cap', async () => {
    start({ cap: '2' });
    for (let count = 0; count < 5; count++) {
      fireEvent.keyDown(terminal(), { key: ordinaryKey });
    }

    expect(document.querySelector('.hacking-code')?.textContent.length).toBe(5);
  });

  it.each(['repeated', 'keyup', 'outside'] as const)('ignores a key that is %s', async (how) => {
    start();
    const key = await hint();
    if (how === 'repeated') {
      fireEvent.keyDown(terminal(), { key, repeat: true });
    } else if (how === 'keyup') {
      fireEvent.keyUp(terminal(), { key });
    } else {
      fireEvent.keyDown(screen.getByRole('button', { name: 'Request a hint' }), { key });
    }
    await pass();

    expect(progress().value).toBe(0);
  });

  it('expires at the end of the time', async () => {
    start({ durationBase: '1', durationPerLevel: '1' });
    await pass(2_000);

    expect(screen.queryByText(/Time expired/)).not.toBeNull();
  });
});
