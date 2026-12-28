import { cleanup, fireEvent, screen, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type {
  FakeHackingChallenges,
  FakeHackingChallengesOptions,
} from '../../stories/fakeApi/fakeHackingChallenges';
import { sampleTarget } from '../../stories/support/HackingTargetPage';
import { scannerReading } from '../../stories/support/scannerReading';
import {
  click,
  comeBack,
  makeHits,
  openAbout,
  openStart,
  openTargetPage,
  pass,
  startGame,
  terminal,
  type,
  typeFor,
} from './openHackingChallenge';
import { removeAnimations, stubAnimations } from '../signedIn/openSignedIn';

const plugCode = 'ABCD-2345';
const longGame: FakeHackingChallengesOptions = {
  secondsLeft: 20,
  requiredHits: 1_000,
  maxKeystrokesPerSecond: 5,
};
const question = 'Give up? It counts as a failure.';

beforeEach(() => {
  vi.useFakeTimers();
});

afterEach(() => {
  cleanup();
  removeAnimations();
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

function plugField() {
  return screen.getByLabelText<HTMLInputElement>('Plug code');
}

function startsIn(requests: readonly { method: string; path: string; body: unknown }[]) {
  return requests.filter(
    ({ method, path }) => method === 'POST' && path.endsWith('/hacking-challenges'),
  );
}

function startsAndClosures(requests: readonly { method: string; path: string }[]) {
  return requests
    .filter(({ method }) => method === 'POST')
    .flatMap(({ path }) =>
      path.endsWith('/hacking-challenges')
        ? ['start']
        : path.endsWith('/closed-requests')
          ? ['closure']
          : [],
    );
}

describe('the start panel', () => {
  it('names the target', async () => {
    await openStart();
    expect(screen.getByRole('dialog').textContent).toContain(sampleTarget.name);
  });

  it('starts nothing by itself', async () => {
    const { requests } = await openStart();
    expect(startsIn(requests)).toEqual([]);
  });

  it('has no plug field when the target takes no plugs', async () => {
    await openStart({}, { target: { ...sampleTarget, takesPlug: false } });
    expect(screen.queryByLabelText('Plug code')).toBeNull();
  });

  it('says no level unless the server told it', async () => {
    await openStart();
    expect(screen.queryByText('Level')).toBeNull();
  });

  it('shows the level the server told', async () => {
    await openStart({}, { target: { ...sampleTarget, level: 4 } });
    expect(screen.getByText('Level').nextSibling?.textContent).toBe('4');
  });

  it('closes without a consequence on Cancel', async () => {
    const { requests } = await openStart();
    click('Cancel');
    await pass(1_000);
    expect(startsIn(requests)).toEqual([]);
  });

  it('keeps a refused plug in its field', async () => {
    await openStart();
    fireEvent.change(plugField(), { target: { value: 'WRONG' } });
    click('Start');
    await pass(100);
    expect([screen.getByRole('alert').textContent, document.activeElement]).toEqual([
      expect.stringContaining('This plug code is not valid.'),
      plugField(),
    ]);
  });

  it('starts without the refused plug once its field is cleared', async () => {
    await openStart();
    fireEvent.change(plugField(), { target: { value: 'WRONG' } });
    click('Start');
    await pass(100);
    fireEvent.change(plugField(), { target: { value: '' } });
    click('Start');
    await pass(100);
    expect(terminal()).toBeTruthy();
  });

  it('counts a cooldown down from the seconds of the server', async () => {
    await openStart({ startsInCooldown: 90 });
    click('Start');
    await pass(100);
    const before = screen.getByRole('timer').textContent;
    await pass(20_000);
    expect([before, screen.getByRole('timer').textContent]).toEqual([
      'You can try again in 1 min 29 s.',
      'You can try again in 1 min 9 s.',
    ]);
  });

  it('leaves a half-typed plug alone at the end of the cooldown', async () => {
    await openStart({ startsInCooldown: 5 });
    click('Start');
    await pass(100);
    plugField().focus();
    fireEvent.change(plugField(), { target: { value: 'ABCD' } });
    plugField().setSelectionRange(4, 4);
    await pass(6_000);
    expect([plugField().selectionStart, plugField().selectionEnd]).toEqual([4, 4]);
  });

  it('leaves the focus on a button of the form at the end of the cooldown', async () => {
    await openStart({ startsInCooldown: 5 });
    click('Start');
    await pass(100);
    const cancel = screen.getByRole('button', { name: 'Cancel' });
    cancel.focus();
    await pass(6_000);
    expect(document.activeElement).toBe(cancel);
  });

  it('does not select a typed plug when the end of the cooldown brings the focus back', async () => {
    await openStart({ startsInCooldown: 5 });
    click('Start');
    await pass(100);
    fireEvent.change(plugField(), { target: { value: 'ABCD' } });
    plugField().setSelectionRange(4, 4);
    await pass(6_000);
    expect([document.activeElement, plugField().selectionStart]).toEqual([plugField(), 4]);
  });

  it('takes no focus from the open plug scanner at the end of the cooldown', async () => {
    await openStart({ startsInCooldown: 5 });
    click('Start');
    await pass(100);
    click('Scan plug');
    await pass(500);
    await pass(6_000);
    expect(document.activeElement).not.toBe(plugField());
  });

  it('gives the plug field the focus at the end of a cooldown the player waited for', async () => {
    await openStart({ startsInCooldown: 5 });
    click('Start');
    await pass(6_000);
    expect(document.activeElement).toBe(plugField());
  });

  it('brings Start back at the end of the cooldown', async () => {
    await openStart({ startsInCooldown: 5 });
    click('Start');
    await pass(100);
    const during = screen.getByRole<HTMLButtonElement>('button', { name: 'Start' }).disabled;
    await pass(6_000);
    const after = screen.getByRole<HTMLButtonElement>('button', { name: 'Start' }).disabled;
    expect([during, after]).toEqual([true, false]);
  });
});

describe('a plug', () => {
  const ways: readonly (readonly [string, () => Promise<void>])[] = [
    [
      'typed',
      async () => {
        fireEvent.change(plugField(), { target: { value: 'abcd 2345' } });
        await pass(100);
      },
    ],
    [
      'scanned with the camera',
      async () => {
        click('Scan plug');
        await pass(500);
      },
    ],
    [
      'entered by a hardware scanner',
      async () => {
        fireEvent.change(plugField(), { target: { value: plugCode } });
        const isAllowed = fireEvent.keyDown(plugField(), { key: 'Enter' });
        if (isAllowed) {
          fireEvent.submit(plugField().form!);
        }
        await pass(100);
      },
    ],
  ];
  const page = { scanner: scannerReading(plugCode) };

  it.each(ways)('%s starts nothing before Start is pressed', async (_way, enter) => {
    const { requests } = await openStart({ plugs: { [plugCode]: 'guarantee' } }, page);
    await enter();
    expect([startsIn(requests), plugField().value === '']).toEqual([[], false]);
  });

  it.each(ways)('%s works once Start is pressed', async (_way, enter) => {
    await openStart({ plugs: { [plugCode]: 'guarantee' } }, page);
    await enter();
    click('Start');
    await pass(100);
    expect(screen.getByRole('heading', { name: 'ACCESS GRANTED' })).toBeTruthy();
  });

  it('gives its field the focus after a scan', async () => {
    await openStart({}, page);
    click('Scan plug');
    await pass(500);
    expect(document.activeElement).toBe(plugField());
  });

  it('is never in an address, a log or the storage of the device', async () => {
    const logs = (['log', 'info', 'warn', 'error', 'debug'] as const).map((method) =>
      vi.spyOn(console, method).mockImplementation(() => undefined),
    );
    const { requests } = await openStart({ plugs: { [plugCode]: 'works' } });
    fireEvent.change(plugField(), { target: { value: plugCode } });
    click('Start');
    await pass(100);
    const places = JSON.stringify([
      requests.map(({ path }) => path),
      window.location.href,
      { ...localStorage },
      { ...sessionStorage },
      logs.map((log) => log.mock.calls),
    ]);
    expect(places).not.toContain(plugCode);
  });
});

describe('the game', () => {
  it('gives the terminal the focus', async () => {
    await startGame();
    expect(document.activeElement).toBe(terminal());
  });

  it('shows neither a hint nor the penalty characters', async () => {
    await startGame();
    expect([
      screen.queryByRole('button', { name: 'Request a hint' }),
      screen.queryByRole('group', { name: 'Penalty characters' }),
    ]).toEqual([null, null]);
  });

  it('moves the progress when the answer comes', async () => {
    await startGame({ requiredHits: 3 });
    await pass(1_000);
    type('a');
    await pass(100);
    expect(screen.getByText('Hits: 1 of 3')).toBeTruthy();
  });

  it('can be played with the keypad', async () => {
    await startGame({ requiredHits: 3 });
    await pass(1_000);
    click('Show accessible keypad');
    click('Enter character A');
    await pass(100);
    expect(screen.getByText('Hits: 1 of 3')).toBeTruthy();
  });

  it('is won with the last hit', async () => {
    const onOpened = vi.fn();
    await startGame({ requiredHits: 3 }, { onOpened });
    await makeHits(3);
    expect([
      screen.getByRole('heading', { name: 'ACCESS GRANTED' }) === document.activeElement,
      onOpened.mock.calls.length,
    ]).toEqual([true, 1]);
  });

  it('gives the focus back to the page at the end', async () => {
    await openTargetPage({ requiredHits: 1 });
    const opener = screen.getByRole('button', { name: 'Hack' });
    opener.focus();
    click('Hack');
    await pass(1_000);
    click('Start');
    await pass(50);
    await makeHits(1);
    click('Close');
    await pass(1_000);
    expect(document.activeElement).toBe(opener);
  });

  it('is lost when the time is over, with the wait until the next try', async () => {
    await startGame({ secondsLeft: 5, cooldownSeconds: 120 });
    await pass(7_000);
    expect([
      screen.getByRole('heading', { name: 'ACCESS DENIED' }) === document.activeElement,
      screen.getByRole('timer').textContent,
    ]).toEqual([true, expect.stringMatching(/^You can try again in 1 min 5\d s\.$/)]);
  });

  it('offers another try after the cooldown', async () => {
    await startGame({ secondsLeft: 5, cooldownSeconds: 10 });
    await pass(20_000);
    click('Try again');
    await pass(100);
    expect(screen.getByRole('button', { name: 'Start' })).toBeTruthy();
  });

  it('gives the plug field the focus for another try', async () => {
    await startGame({ secondsLeft: 5, cooldownSeconds: 10 });
    await pass(20_000);
    screen.getByRole('button', { name: 'Try again' }).focus();
    click('Try again');
    await pass(100);
    expect(document.activeElement).toBe(plugField());
  });

  it('opens an unprotected target at once', async () => {
    await startGame({ isUnprotected: true });
    expect(screen.getByRole('heading', { name: 'ACCESS GRANTED' })).toBeTruthy();
  });

  it('tells that the target has changed, with a way back', async () => {
    await startGame({ requiredHits: 1, targetChanges: true });
    await makeHits(1);
    const text = screen.getByRole('alert').textContent;
    click('Try again');
    await pass(100);
    expect([text, screen.queryByRole('button', { name: 'Start' }) !== null]).toEqual([
      expect.stringContaining('The target has changed.'),
      true,
    ]);
  });

  it('announces that the time runs out', async () => {
    await startGame({ secondsLeft: 20 });
    await pass(11_000);
    expect(screen.getByText('10 seconds left.').getAttribute('role')).toBe('status');
  });

  it('uses the words of a feature that is no break-in', async () => {
    const words = { title: 'Tracking', succeeded: 'TRACE COMPLETE', failed: 'TRACE LOST' };
    await startGame({ secondsLeft: 2 }, { words });
    await pass(4_000);
    expect(screen.getByRole('heading', { name: 'TRACE LOST' })).toBeTruthy();
  });

  it('speaks Italian', async () => {
    await openStart({ secondsLeft: 2 }, { locale: 'it' });
    click('Avvia');
    await pass(4_000);
    expect(screen.getByRole('heading', { name: 'ACCESSO NEGATO' })).toBeTruthy();
  });
});

describe('the time', () => {
  it.each([
    ['ahead of', 3_600_000],
    ['behind', -3_600_000],
  ])('comes from the server when the device clock is %s it', async (_words, offset) => {
    vi.setSystemTime(Date.now() + offset);
    await startGame({ secondsLeft: 20 });
    vi.setSystemTime(Date.now() + offset);
    await pass(5_000);
    expect(screen.getByLabelText('Time remaining').textContent).toMatch(/^1[45]s$/);
  });
});

describe('a weak connection', () => {
  /** Plays a whole game at the cap and returns the hits the server counted. */
  async function hitsWith(trouble: {
    readonly latencyMs?: number;
    readonly outage?: { readonly from: number; readonly seconds: number };
  }): Promise<number> {
    const { server, network } = await startGame(longGame);
    network.latencyMs = trouble.latencyMs ?? 0;
    const { outage } = trouble;
    if (outage !== undefined) {
      setTimeout(() => (network.isDown = true), outage.from * 1_000);
      setTimeout(() => (network.isDown = false), (outage.from + outage.seconds) * 1_000);
    }
    await typeFor(19.8, 5);
    await pass(15_000);
    cleanup();
    return server.hits;
  }

  it.each([
    ['answers that take 2 seconds', { latencyMs: 2_000 }],
    ['answers that take 4 seconds', { latencyMs: 4_000 }],
    ['5 seconds without a connection', { outage: { from: 8, seconds: 5 } }],
    ['no connection from 1 second before the end', { outage: { from: 19, seconds: 5 } }],
  ])('costs no key with %s', async (_words, trouble) => {
    expect(await hitsWith(trouble)).toBe(await hitsWith({}));
  });

  it.each(['requestLost', 'answerLost'] as const)('plays a key once after %s', async (loss) => {
    const { server } = await startGame(longGame, {
      prepare: (challenges) => challenges.interrupt('POST /:id/keys', loss),
    });
    await pass(2_000);
    type('a');
    await pass(5_000);
    expect(server.hits).toBe(1);
  });

  it('gives the waiting keys new numbers when the server misses earlier ones', async () => {
    const { server } = await startGame(longGame);
    await makeHits(2);
    server.forgetLastHit();
    type('a');
    type('a');
    await pass(3_000);
    expect(server.hits).toBe(3);
  });

  it('sends the keys again after another change was saved first', async () => {
    const { server } = await startGame(longGame, {
      prepare: (challenges) =>
        challenges.interrupt('POST /:id/keys', { status: 409, code: 'errors.concurrentChange' }),
    });
    await makeHits(2);
    await pass(2_000);
    expect(server.hits).toBe(2);
  });

  it('waits as long as the server asks after too many requests', async () => {
    const { server } = await startGame(longGame, {
      prepare: (challenges) =>
        challenges.interrupt('POST /:id/keys', {
          status: 429,
          code: 'errors.tooManyChallengeRequests',
          retryAfterSeconds: 2,
        }),
    });
    await makeHits(2);
    await pass(1_300);
    const during = server.hits;
    await pass(1_000);
    expect([during, server.hits]).toEqual([0, 2]);
  });

  it('is told after 3 seconds without an answer', async () => {
    const { network } = await startGame(longGame);
    network.latencyMs = 60_000;
    type('a');
    await pass(2_900);
    const before = screen.queryByText('Weak signal. Keep typing.');
    await pass(200);
    expect([before, screen.queryByText('Weak signal. Keep typing.') !== null]).toEqual([
      null,
      true,
    ]);
  });

  it('offers to ask again when no answer tells how it ended', async () => {
    const { network } = await startGame({ secondsLeft: 5 });
    network.isDown = true;
    await pass(20_000);
    network.isDown = false;
    click('Retry');
    await pass(100);
    expect(screen.getByRole('heading', { name: 'ACCESS DENIED' })).toBeTruthy();
  });

  it('goes on with the challenge of a start whose answer was lost', async () => {
    const { server } = await startGame(longGame, {
      prepare: (challenges) => challenges.interrupt('POST', 'answerLost'),
    });
    click('Start');
    await pass(3_000);
    type('a');
    await pass(100);
    expect(server.hits).toBe(1);
  });

  it('closes a start without an answer when the player leaves', async () => {
    const { requests } = await startGame(longGame, {
      prepare: (challenges) => challenges.interrupt('POST', 'requestLost'),
    });
    click('Cancel');
    await pass(1_000);
    expect(startsAndClosures(requests)).toEqual(['start', 'closure']);
  });

  it('gives up the challenge of a start whose answer was lost when the player leaves', async () => {
    const { server } = await startGame(longGame, {
      prepare: (challenges) => challenges.interrupt('POST', 'answerLost'),
    });
    click('Cancel');
    await pass(1_000);
    expect(server.isRunning).toBe(false);
  });

  it('gives up a challenge whose start is answered after the player has left', async () => {
    const { server, network } = await openStart(longGame, {
      prepare: (challenges) => challenges.interrupt('POST /closed-requests', 'requestLost'),
    });
    network.latencyMs = 2_000;
    click('Start');
    await pass(2_500);
    click('Cancel');
    await pass(8_000);
    expect([server.wasStarted, server.isRunning]).toEqual([true, false]);
  });

  it('gives up an earlier start that the player leaves while it is loading', async () => {
    const { server, network } = await startGame(longGame, {
      prepare: (challenges) => challenges.interrupt('POST', 'answerLost'),
    });
    fireEvent.change(plugField(), { target: { value: plugCode } });
    network.latencyMs = 2_000;
    click('Start');
    await pass(5_000);
    fireEvent.keyDown(document.body, { key: 'Escape' });
    await pass(8_000);
    expect(server.isRunning).toBe(false);
  });
});

describe('a panel that is still folding away', () => {
  /** Cancels a start whose answer comes while the panel folds away. */
  async function cancelJustBeforeTheAnswer() {
    const { server, network } = await openStart(longGame);
    const animations = stubAnimations();
    network.latencyMs = 2_000;
    click('Start');
    await pass(3_900);
    click('Cancel');
    await pass(500);
    return { server, animations };
  }

  it('gives up a challenge that starts meanwhile', async () => {
    const { server, animations } = await cancelJustBeforeTheAnswer();
    const during = server.isRunning;
    animations.finishAll();
    await pass(5_000);
    expect([during, server.isRunning]).toEqual([true, false]);
  });

  it('goes on with a challenge that starts meanwhile when it is opened again', async () => {
    const { server, animations } = await cancelJustBeforeTheAnswer();
    click('Hack');
    animations.finishAll();
    await pass(5_000);
    expect([server.isRunning, terminal().isConnected]).toEqual([true, true]);
  });

  const otherTarget = { ...sampleTarget, id: 'another', name: 'Cargo manifest' };

  it('shows nothing of its target when another one is opened', async () => {
    await startGame({ requiredHits: 1 }, { otherTarget });
    await makeHits(1);
    stubAnimations();
    click('Close');
    await pass(100);
    click('Hack the other');
    await pass(100);
    expect([
      screen.queryByRole('heading', { name: 'ACCESS GRANTED' }),
      screen.queryByRole('button', { name: 'Start' }) !== null,
    ]).toEqual([null, true]);
  });

  it('does not play its challenge under the name of another target', async () => {
    const { server, network } = await openStart(longGame, { otherTarget });
    stubAnimations();
    network.latencyMs = 2_000;
    click('Start');
    await pass(3_900);
    click('Cancel');
    click('Hack the other');
    await pass(8_000);
    expect([
      server.isRunning,
      screen.queryByRole('group', { name: 'Fictional terminal display' }),
    ]).toEqual([false, null]);
  });

  it('gives up an earlier start that is loaded meanwhile', async () => {
    const { server, network } = await startGame(longGame, {
      prepare: (challenges) => challenges.interrupt('POST', 'answerLost'),
    });
    const animations = stubAnimations();
    fireEvent.change(plugField(), { target: { value: plugCode } });
    network.latencyMs = 2_000;
    click('Start');
    await pass(5_900);
    fireEvent.keyDown(document.body, { key: 'Escape' });
    await pass(500);
    animations.finishAll();
    await pass(5_000);
    expect(server.isRunning).toBe(false);
  });

  it('goes on with a continued challenge that is loaded meanwhile when Hack opens it again', async () => {
    const running = { target: sampleTarget.kind, targetId: sampleTarget.id };
    const { server, network } = await openTargetPage({ ...longGame, running });
    const animations = stubAnimations();
    network.latencyMs = 2_000;
    click('Continue');
    await pass(1_900);
    fireEvent.keyDown(document.body, { key: 'Escape' });
    await pass(500);
    click('Hack');
    animations.finishAll();
    await pass(1_000);
    type('a');
    await pass(3_000);
    expect(server.hits).toBe(1);
  });

  it('leaves a continued challenge running that is loaded meanwhile', async () => {
    const running = { target: sampleTarget.kind, targetId: sampleTarget.id };
    const { server, network } = await openTargetPage({ ...longGame, running });
    const animations = stubAnimations();
    network.latencyMs = 2_000;
    click('Continue');
    await pass(1_900);
    fireEvent.keyDown(document.body, { key: 'Escape' });
    await pass(500);
    animations.finishAll();
    await pass(5_000);
    expect(server.isRunning).toBe(true);
  });
});

describe('a page with unsaved text behind the panel', () => {
  const textQuestion = 'Save your changes before you leave?';

  function typeNote() {
    fireEvent.change(screen.getByLabelText('Note'), { target: { value: 'Ask Vex' } });
  }

  function questions() {
    return [question, textQuestion].filter(
      (name) => screen.queryByRole('dialog', { name }) !== null,
    );
  }

  async function answer(asked: string, name: string) {
    fireEvent.click(
      within(screen.getByRole('dialog', { name: asked })).getByRole('button', { name }),
    );
    await pass(1_000);
  }

  async function openStartWithNote() {
    await openTargetPage({ requiredHits: 1 }, { hasNote: true });
    typeNote();
    click('Hack');
    await pass(1_000);
  }

  async function startGameWithNote() {
    await openStartWithNote();
    click('Start');
    await pass(100);
  }

  it('asks about the text after a game has ended', async () => {
    await startGameWithNote();
    await makeHits(1);
    click('Close');
    await pass(1_000);
    openAbout();
    await pass(500);
    expect(questions()).toEqual([textQuestion]);
  });

  it('asks about the game first when the player leaves the page', async () => {
    await startGameWithNote();
    openAbout();
    await pass(500);
    expect(questions()).toEqual([question]);
  });

  it('asks about the text once the player gives up the game to leave the page', async () => {
    await startGameWithNote();
    openAbout();
    await pass(500);
    await answer(question, 'Give up');
    expect(questions()).toEqual([textQuestion]);
  });

  it('is left after both answers', async () => {
    await startGameWithNote();
    openAbout();
    await pass(500);
    await answer(question, 'Give up');
    await answer(textQuestion, "Don't save");
    expect(screen.queryByRole('link', { name: 'Back to the target' })).not.toBeNull();
  });

  it('asks nothing when the player closes the start panel, which keeps the text', async () => {
    await openStartWithNote();
    fireEvent.keyDown(document.body, { key: 'Escape' });
    await pass(1_000);
    expect(screen.queryByRole('dialog')).toBeNull();
  });

  it('asks only about the game when the player closes the panel', async () => {
    await startGameWithNote();
    fireEvent.keyDown(document.body, { key: 'Escape' });
    await pass(500);
    await answer(question, 'Give up');
    expect(screen.queryByRole('dialog')).toBeNull();
  });

  it('still asks about the text after the player gave up the game and closed the panel', async () => {
    await startGameWithNote();
    fireEvent.keyDown(document.body, { key: 'Escape' });
    await pass(500);
    await answer(question, 'Give up');
    openAbout();
    await pass(500);
    expect(questions()).toEqual([textQuestion]);
  });
});

describe('a panel that is opened again before the last one has finished', () => {
  /** Cancels a start that the server has carried out, but whose answer is still far away, and opens the panel again. */
  async function reopenAfterSlowStart(...[options, page]: Parameters<typeof openStart>) {
    const opened = await openStart({ ...longGame, cooldownSeconds: 0, ...options }, page);
    opened.network.latencyMs = 10_000;
    click('Start');
    await pass(16_000);
    opened.network.latencyMs = 200;
    click('Cancel');
    click('Hack');
    return opened;
  }

  it('keeps its own game', async () => {
    const { server, network } = await reopenAfterSlowStart();
    network.slowAddress = '/give-up';
    click('Start');
    await pass(8_000);
    type('a');
    await pass(500);
    expect([server.isRunning, server.hits]).toEqual([true, 1]);
  });

  it('starts without waiting for the lost answer of the last one', async () => {
    await reopenAfterSlowStart();
    click('Start');
    await pass(2_000);
    expect(terminal().isConnected).toBe(true);
  });

  it('is offered no challenge that has ended meanwhile', async () => {
    const { network } = await reopenAfterSlowStart();
    click('Start');
    await pass(8_000);
    network.slowAddress = '/give-up';
    fireEvent.keyDown(document.body, { key: 'Escape' });
    await pass(500);
    fireEvent.click(
      within(screen.getByRole('dialog', { name: question })).getByRole('button', {
        name: 'Give up',
      }),
    );
    await pass(8_000);
    expect(screen.queryByRole('button', { name: 'Continue' })).toBeNull();
  });

  it('tells the page once what both of them did', async () => {
    const onGone = vi.fn();
    await reopenAfterSlowStart({ isUnprotected: true }, { onGone });
    click('Cancel');
    await pass(20_000);
    expect(onGone.mock.calls).toEqual([['opened']]);
  });

  it('tells the page nothing while it is open', async () => {
    const onGone = vi.fn();
    await reopenAfterSlowStart({}, { onGone });
    await pass(20_000);
    expect(onGone).not.toHaveBeenCalled();
  });
});

describe('a page the player leaves and comes back to', () => {
  it('lets no earlier panel end the new game', async () => {
    const { server, network } = await openStart({ ...longGame, cooldownSeconds: 0 });
    network.latencyMs = 10_000;
    click('Start');
    await pass(16_000);
    network.latencyMs = 200;
    network.slowAddress = '/give-up';
    openAbout();
    await pass(500);
    await comeBack();
    click('Hack');
    await pass(100);
    click('Start');
    await pass(8_000);
    type('a');
    await pass(500);
    expect([server.isRunning, server.hits]).toEqual([true, 1]);
  });

  it('offers no challenge that an earlier panel is still giving up', async () => {
    const { network } = await startGame(longGame);
    network.slowAddress = '/give-up';
    openAbout();
    await pass(500);
    fireEvent.click(
      within(screen.getByRole('dialog', { name: question })).getByRole('button', {
        name: 'Give up',
      }),
    );
    await pass(500);
    await comeBack();
    await pass(8_000);
    expect(screen.queryByRole('button', { name: 'Continue' })).toBeNull();
  });
});

describe('a page whose panel has gone', () => {
  async function leaveAndGiveUp() {
    fireEvent.keyDown(document.body, { key: 'Escape' });
    await pass(500);
    fireEvent.click(
      within(screen.getByRole('dialog', { name: question })).getByRole('button', {
        name: 'Give up',
      }),
    );
    await pass(8_000);
  }

  it('learns of a win that is answered after the player has left', async () => {
    const onGone = vi.fn();
    const { network } = await startGame({ requiredHits: 1 }, { onGone });
    await pass(1_000);
    network.latencyMs = 2_000;
    type('a');
    await leaveAndGiveUp();
    expect(onGone.mock.calls).toEqual([['opened']]);
  });

  it('learns that the target is still closed after a give-up', async () => {
    const onGone = vi.fn();
    await startGame({}, { onGone });
    await leaveAndGiveUp();
    expect(onGone.mock.calls).toEqual([['notOpened']]);
  });

  /** Wins a game whose winning key is counted, but never answered. */
  async function winUnheard(
    onGone: () => void,
    { isContinued, lostGiveUps }: { readonly isContinued: boolean; readonly lostGiveUps: number },
  ) {
    const options = { requiredHits: 1, secondsLeft: 30 };
    const page = {
      onGone,
      prepare: (challenges: FakeHackingChallenges) => {
        for (let lost = 0; lost < 20; lost += 1) {
          challenges.interrupt('POST /:id/keys', 'answerLost');
        }
        for (let lost = 0; lost < lostGiveUps; lost += 1) {
          challenges.interrupt('POST /:id/give-up', 'requestLost');
        }
      },
    };
    const running = { target: sampleTarget.kind, targetId: sampleTarget.id };
    const opened = isContinued
      ? await openTargetPage({ ...options, running }, page)
      : await startGame(options, page);
    if (isContinued) {
      click('Continue');
    }
    await pass(1_500);
    type('a');
    await pass(100);
    return opened;
  }

  it.each([
    ['started', false],
    ['continued', true],
  ])(
    'learns of an unheard win of a %s challenge whose first give-up is lost',
    async (_way, isContinued) => {
      const onGone = vi.fn();
      await winUnheard(onGone, { isContinued, lostGiveUps: 1 });
      await leaveAndGiveUp();
      expect(onGone.mock.calls).toEqual([['opened']]);
    },
  );

  it('learns that nobody knows how a challenge ended', async () => {
    const onGone = vi.fn();
    await winUnheard(onGone, { isContinued: false, lostGiveUps: 5 });
    await leaveAndGiveUp();
    expect(onGone.mock.calls).toEqual([['unknown']]);
  });

  it('learns that nobody knows what an unanswered start did', async () => {
    const onGone = vi.fn();
    const { network } = await startGame(
      { isUnprotected: true },
      { onGone, prepare: (challenges) => challenges.interrupt('POST', 'answerLost') },
    );
    network.isDown = true;
    click('Cancel');
    await pass(1_000);
    expect(onGone.mock.calls).toEqual([['unknown']]);
  });

  it('learns of the win of a continued challenge that is closed after silence', async () => {
    const onGone = vi.fn();
    const running = { target: sampleTarget.kind, targetId: sampleTarget.id };
    const { network } = await openTargetPage(
      { requiredHits: 1, secondsLeft: 5, running },
      {
        onGone,
        prepare: (challenges) => challenges.interrupt('POST /:id/keys', 'answerLost'),
      },
    );
    click('Continue');
    await pass(1_500);
    type('a');
    await pass(100);
    network.isDown = true;
    await pass(20_000);
    network.isDown = false;
    click('Close');
    await pass(1_000);
    expect(onGone.mock.calls).toEqual([['opened']]);
  });

  const starts: readonly (readonly [string, FakeHackingChallengesOptions])[] = [
    ['an unprotected target', { isUnprotected: true }],
    ['a plug that wins at once', { plugs: { [plugCode]: 'guarantee' } }],
  ];

  it.each(starts)(
    'learns that %s was opened by a start answered too late',
    async (_way, options) => {
      const onGone = vi.fn();
      const { network } = await openStart(options, {
        onGone,
        prepare: (challenges) => challenges.interrupt('POST /closed-requests', 'requestLost'),
      });
      fireEvent.change(plugField(), { target: { value: options.plugs ? plugCode : '' } });
      network.latencyMs = 2_000;
      click('Start');
      await pass(2_500);
      click('Cancel');
      await pass(8_000);
      expect(onGone.mock.calls).toEqual([['opened']]);
    },
  );

  it.each(starts)('learns that %s was opened by a start never answered', async (_way, options) => {
    const onGone = vi.fn();
    await openStart(options, {
      onGone,
      prepare: (challenges) => challenges.interrupt('POST', 'answerLost'),
    });
    fireEvent.change(plugField(), { target: { value: options.plugs ? plugCode : '' } });
    click('Start');
    await pass(100);
    click('Cancel');
    await pass(1_000);
    expect(onGone.mock.calls).toEqual([['opened']]);
  });
});

describe('giving up', () => {
  const ways: readonly (readonly [string, () => void])[] = [
    ['Give up', () => click('Give up')],
    ['Escape', () => fireEvent.keyDown(document.body, { key: 'Escape' })],
    ['the About link', () => fireEvent.click(screen.getByRole('link', { name: 'About' }))],
  ];

  function gaveUp(requests: readonly { path: string }[]) {
    return requests.some(({ path }) => path.endsWith('/give-up'));
  }

  function answer(name: string) {
    fireEvent.click(
      within(screen.getByRole('dialog', { name: question })).getByRole('button', { name }),
    );
  }

  it.each(ways)('asks first after %s', async (_way, leave) => {
    const { requests } = await startGame();
    leave();
    await pass(500);
    expect([screen.queryByRole('dialog', { name: question }) !== null, gaveUp(requests)]).toEqual([
      true,
      false,
    ]);
  });

  it.each(ways)('counts as a failure after %s', async (_way, leave) => {
    const { requests } = await startGame();
    leave();
    await pass(500);
    answer('Give up');
    await pass(1_000);
    expect(gaveUp(requests)).toBe(true);
  });

  it('gives up again on Close when the first request was lost', async () => {
    const { server } = await startGame(longGame, {
      prepare: (challenges) => challenges.interrupt('POST /:id/give-up', 'requestLost'),
    });
    click('Give up');
    await pass(500);
    answer('Give up');
    await pass(1_000);
    click('Close');
    await pass(1_000);
    expect(server.isRunning).toBe(false);
  });

  it('is sent once when the player leaves before its answer', async () => {
    const { requests, network } = await startGame();
    fireEvent.keyDown(document.body, { key: 'Escape' });
    await pass(500);
    network.latencyMs = 2_000;
    answer('Give up');
    await pass(8_000);
    expect(requests.filter(({ path }) => path.endsWith('/give-up'))).toHaveLength(1);
  });

  it('is retried once when the player leaves before the answer to the retry', async () => {
    const { requests, network } = await startGame(longGame, {
      prepare: (challenges) => challenges.interrupt('POST /:id/give-up', 'requestLost'),
    });
    click('Give up');
    await pass(500);
    answer('Give up');
    await pass(1_000);
    network.latencyMs = 2_000;
    click('Retry');
    await pass(100);
    fireEvent.keyDown(document.body, { key: 'Escape' });
    await pass(8_000);
    expect(requests.filter(({ path }) => path.endsWith('/give-up'))).toHaveLength(2);
  });

  it('is over before the page asks for a running challenge again, also when retried', async () => {
    const { network } = await startGame(longGame, {
      prepare: (challenges) => challenges.interrupt('POST /:id/give-up', 'requestLost'),
    });
    click('Give up');
    await pass(500);
    answer('Give up');
    await pass(1_000);
    network.slowAddress = '/give-up';
    click('Retry');
    await pass(100);
    fireEvent.keyDown(document.body, { key: 'Escape' });
    await pass(8_000);
    expect(screen.queryByRole('button', { name: 'Continue' })).toBeNull();
  });

  it('shows the end with the wait', async () => {
    await startGame({ cooldownSeconds: 30 });
    click('Give up');
    await pass(500);
    answer('Give up');
    await pass(1_000);
    expect(screen.getByRole('heading', { name: 'ACCESS DENIED' })).toBeTruthy();
  });

  it('goes on in the terminal when the player keeps playing', async () => {
    await startGame();
    click('Give up');
    await pass(500);
    answer('Keep playing');
    await pass(1_000);
    expect(document.activeElement).toBe(terminal());
  });

  it('takes the question away when the game ends meanwhile', async () => {
    await startGame({ secondsLeft: 5 });
    click('Give up');
    await pass(8_000);
    expect([
      screen.queryByRole('dialog', { name: question }),
      screen.queryByRole('heading', { name: 'ACCESS DENIED' }) !== null,
    ]).toEqual([null, true]);
  });

  it('leaves the focus on the end when the game ends behind the question', async () => {
    const focus = HTMLElement.prototype.focus;
    vi.spyOn(HTMLElement.prototype, 'focus').mockImplementation(function (this: HTMLElement) {
      if (this.closest('[inert]') === null) {
        focus.call(this);
      }
    });
    await startGame({ secondsLeft: 5 });
    click('Give up');
    await pass(8_000);
    expect(document.activeElement).toBe(screen.getByRole('heading', { name: 'ACCESS DENIED' }));
  });

  it('asks nothing before the game has started', async () => {
    await openStart();
    fireEvent.keyDown(document.body, { key: 'Escape' });
    await pass(1_000);
    expect(screen.queryByRole('dialog')).toBeNull();
  });
});

describe('a challenge that still runs', () => {
  const running = { target: sampleTarget.kind, targetId: sampleTarget.id };

  it('is offered on the page of its target', async () => {
    await openTargetPage({ running });
    expect(
      screen.getByText('A challenge is still running: Captain’s datapad.').textContent,
    ).toBeTruthy();
  });

  it('is offered no longer than its time lasts', async () => {
    await openTargetPage({ running, secondsLeft: 20 });
    await pass(15_000);
    const before = screen.queryByRole('button', { name: 'Continue' });
    await pass(6_000);
    expect([before !== null, screen.queryByRole('button', { name: 'Continue' })]).toEqual([
      true,
      null,
    ]);
  });

  it('is not offered on the page of another target', async () => {
    await openTargetPage({ running: { ...running, targetId: 'another' } });
    expect(screen.queryByRole('button', { name: 'Continue' })).toBeNull();
  });

  it('goes on in the terminal', async () => {
    await openTargetPage({ running });
    click('Continue');
    await pass(1_000);
    expect(document.activeElement).toBe(terminal());
  });

  it('goes on when the player starts another for the same target', async () => {
    await startGame({ running });
    expect(terminal()).toBeTruthy();
  });

  it('is not offered any more once it was won after Start', async () => {
    await startGame({ running, requiredHits: 1 });
    await makeHits(1);
    click('Close');
    await pass(1_000);
    expect(screen.queryByRole('button', { name: 'Continue' })).toBeNull();
  });

  it('is not offered any more after a give-up that reaches the server late', async () => {
    const { network } = await startGame({ running });
    network.slowAddress = '/give-up';
    fireEvent.keyDown(document.body, { key: 'Escape' });
    await pass(500);
    fireEvent.click(
      within(screen.getByRole('dialog', { name: question })).getByRole('button', {
        name: 'Give up',
      }),
    );
    await pass(3_000);
    const during = screen.queryByRole('button', { name: 'Continue' });
    await pass(3_000);
    expect([during, screen.queryByRole('button', { name: 'Continue' })]).toEqual([null, null]);
  });

  it('is offered again when the player closes the start panel', async () => {
    await openStart({ running });
    click('Cancel');
    await pass(1_000);
    expect(screen.getByRole('button', { name: 'Continue' })).toBeTruthy();
  });

  it('is offered again when the player leaves while it is loading', async () => {
    const { network } = await openTargetPage({ running });
    network.latencyMs = 2_000;
    click('Continue');
    await pass(500);
    fireEvent.keyDown(document.body, { key: 'Escape' });
    await pass(5_000);
    expect(screen.getByRole('button', { name: 'Continue' })).toBeTruthy();
  });

  it('refuses a start for another target', async () => {
    await startGame({ running: { ...running, targetId: 'another' } });
    await pass(500);
    expect(screen.getByRole('alert').textContent).toContain('You are already in a challenge.');
  });
});
