import { act, cleanup, fireEvent, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { FakeBreaches, type FakeBreachesOptions } from '../../stories/fakeApi/fakeBreaches';
import { FakeDatapads, sampleDatapad } from '../../stories/fakeApi/fakeDatapads';
import {
  computerFeature,
  FakeEncryption,
  type ComputerSkill,
} from '../../stories/fakeApi/fakeEncryption';
import {
  FakeHackingChallenges,
  type FakeHackingChallengesOptions,
} from '../../stories/fakeApi/fakeHackingChallenges';
import { FakeMailbox, mailboxFeature, receivedMessage } from '../../stories/fakeApi/fakeMailbox';
import { FakeStorage } from '../../stories/fakeApi/fakeStorage';
import { facts, openPlayerPage, press, type TestLocale } from '../identification/cardPage';
import { removeAnimations, settle } from '../signedIn/openSignedIn';

const words = {
  en: {
    section: 'Remote hacking',
    empty: 'No other network can be reached from here.',
    hack: 'Hack Enemy Net',
    goBack: 'Go back to Enemy Net',
    start: 'Start',
    close: 'Close',
    leave: 'Leave',
    back: 'Back',
    ended: 'The connection was closed.',
    gone: 'This network can no longer be reached from here.',
  },
  it: {
    section: 'Hacking remoto',
    empty: "Da qui non si raggiunge nessun'altra rete.",
    hack: 'Hackera Enemy Net',
    goBack: 'Torna a Enemy Net',
    start: 'Avvia',
    close: 'Chiudi',
    leave: 'Esci',
    back: 'Indietro',
    ended: 'La connessione è stata chiusa.',
    gone: 'Questa rete non è più raggiungibile da qui.',
  },
} as const;

const enemy = { networkId: 'enemy', name: 'Enemy Net', level: 4 };
const openInbox = {
  nodeId: 'inbox-rook',
  kind: 'inbox',
  label: 'rook@enemy',
  isOpen: true,
} as const;
const vault = { networkId: 'vault', name: 'Vault Net', level: 2 };

interface Setting {
  readonly locale?: TestLocale;
  readonly page?: string;
  readonly breaches?: FakeBreachesOptions;
  readonly challenges?: FakeHackingChallengesOptions;
  readonly skills?: readonly ComputerSkill[];
  readonly prepare?: (breaches: FakeBreaches, challenges: FakeHackingChallenges) => void;
}

function openPage({
  locale = 'en',
  page = 'computer',
  breaches: options = {},
  challenges: challengeOptions = { isUnprotected: true },
  skills = ['hacking', 'remoteHacking'],
  prepare = () => undefined,
}: Setting = {}) {
  const breaches = new FakeBreaches({ remoteNetworks: [enemy, vault], ...options });
  const challenges = new FakeHackingChallenges(challengeOptions);
  challenges.whenOpened((targetId) => breaches.breach(targetId));
  prepare(breaches, challenges);
  const mailbox = new FakeMailbox([]);
  const requests = openPlayerPage({
    locale,
    page,
    features: [computerFeature, mailboxFeature],
    server: {
      breaches,
      hackingChallenges: challenges,
      mailbox,
      datapads: new FakeDatapads([sampleDatapad()], new FakeStorage()),
      encryption: new FakeEncryption({ skills }),
    },
  });
  return { breaches, mailbox, requests };
}

/** Opens the page of a remote breach that is there already. */
function openBreach(setting: Setting = {}) {
  return openPage({
    page: 'remote-hacking',
    ...setting,
    breaches: { remoteSession: 'enemy', ...setting.breaches },
  });
}

async function hackEnemy(locale: TestLocale = 'en') {
  await press(words[locale].hack);
  await press(words[locale].start);
  await press(words[locale].close);
}

/** Opens Home behind the panel, as the browser's Back does. */
function goHome() {
  fireEvent.click(document.querySelector('a[href="/networks/public/home"]')!);
}

function section(locale: TestLocale = 'en') {
  return screen.findByRole('region', { name: words[locale].section });
}

/** The page asks at once whether the connection is still there, as it does when the browser shows it again. */
function showPageAgain() {
  act(() => {
    window.dispatchEvent(new Event('pageshow'));
  });
}

describe('Remote hacking (SPEC-50)', () => {
  beforeEach(() => window.localStorage.clear());

  afterEach(() => {
    cleanup();
    removeAnimations();
    vi.unstubAllGlobals();
  });

  describe('section', () => {
    it.each(['en', 'it'] as const)('lists in %s the networks of a bridge', async (locale) => {
      openPage({ locale });

      expect(await within(await section(locale)).findByText(words[locale].hack)).toBeTruthy();
    });

    it('is not there without the skill', async () => {
      openPage({ skills: ['hacking'] });
      await screen.findByRole('heading', { name: 'Hack a datapad' });

      expect(screen.queryByText(words.en.section)).toBeNull();
    });

    it.each(['en', 'it'] as const)('says in %s that there is no bridge', async (locale) => {
      openPage({ locale, breaches: { remoteNetworks: [] } });

      expect(await screen.findByText(words[locale].empty)).toBeTruthy();
    });

    it('can load the list again after a failure', async () => {
      openPage({
        prepare: (breaches) =>
          breaches.interrupt('GET /computer/remote-networks', {
            status: 500,
            code: 'errors.requestFailed',
          }),
      });
      await press('Retry');

      expect(await screen.findByRole('button', { name: words.en.hack })).toBeTruthy();
    });

    it.each([true, false])('tells a level only when the game does (%s)', async (showsLevels) => {
      openPage({ breaches: { showsLevels } });
      await press(words.en.hack);
      await screen.findByRole('button', { name: words.en.start });

      expect(facts().some(([term, level]) => term === 'Level' && level === '4')).toBe(showsLevels);
    });

    it('never offers a plug', async () => {
      openPage();
      await press(words.en.hack);
      await screen.findByRole('button', { name: words.en.start });

      expect(screen.queryByLabelText('Plug code')).toBeNull();
    });

    it.each(['en', 'it'] as const)('says in %s that a bridge is gone', async (locale) => {
      openPage({
        locale,
        prepare: (_, challenges) =>
          challenges.interrupt('POST', { status: 409, code: 'errors.bridgeGone' }),
      });
      await press(words[locale].hack);
      await press(words[locale].start);

      expect(await screen.findByText(words[locale].gone)).toBeTruthy();
    });

    it('drops the network once its bridge is gone', async () => {
      const { breaches } = openPage({
        prepare: (_, challenges) =>
          challenges.interrupt('POST', { status: 409, code: 'errors.bridgeGone' }),
      });
      await press(words.en.hack);
      breaches.removeBridge('enemy');
      await press(words.en.start);
      await screen.findByText(words.en.gone);
      await press('Cancel');

      await waitFor(() => expect(screen.queryByRole('button', { name: words.en.hack })).toBeNull());
    });

    it('offers a challenge that still runs by the name of its network', async () => {
      openPage({ challenges: { running: { target: 'network', targetId: 'enemy' } } });

      expect(await screen.findByText('A challenge is still running: Enemy Net.')).toBeTruthy();
    });
  });

  describe('breach', () => {
    it.each(['en', 'it'] as const)('opens in %s once the network is hacked', async (locale) => {
      openPage({ locale });
      await hackEnemy(locale);

      expect(await screen.findByRole('button', { name: words[locale].leave })).toBeTruthy();
    });

    it('does not pull back a player who left the page after a win', async () => {
      openPage();
      await press(words.en.hack);
      await press(words.en.start);
      await screen.findByRole('heading', { name: 'ACCESS GRANTED' });
      goHome();
      await screen.findByRole('heading', { name: 'Kira' });
      await settle();

      expect(screen.queryByRole('button', { name: words.en.leave })).toBeNull();
    });

    it('keeps count of the messages that come in meanwhile', async () => {
      const { mailbox } = openPage();
      await section();
      await settle();
      await hackEnemy();
      await screen.findByRole('button', { name: words.en.leave });
      mailbox.deliver(receivedMessage());
      await press(words.en.leave);

      expect(await screen.findAllByText('1 new unread message')).not.toEqual([]);
    });

    it('shows the background image of the breached network', async () => {
      openBreach({
        breaches: { remoteNetworks: [{ ...enemy, backgroundImageHref: '/api/v1/enemy.png' }] },
      });
      await screen.findByRole('button', { name: words.en.leave });

      expect(document.body.innerHTML).toContain('/api/v1/enemy.png');
    });

    it('starts the challenge of the network', async () => {
      const { requests } = openPage();
      await hackEnemy();

      expect(
        requests.find(({ method, path }) => method === 'POST' && path.endsWith('-challenges'))
          ?.body,
      ).toMatchObject({ target: 'network', targetId: 'enemy' });
    });

    it('shows the name of the breached network and not that of the signed-in one', async () => {
      openBreach();
      await screen.findByRole('button', { name: words.en.leave });

      expect([
        screen.queryAllByText('Enemy Net').length > 0,
        screen.queryByText('Public Net'),
      ]).toEqual([true, null]);
    });

    it.each(['en', 'it'] as const)('goes back in %s to the Computer with Leave', async (locale) => {
      openBreach({ locale });
      await press(words[locale].leave);

      expect(await section(locale)).toBeTruthy();
    });

    it('ends with Leave, and does not sign the hacker out', async () => {
      const { breaches, requests } = openBreach();
      await press(words.en.leave);
      await section();

      expect([
        breaches.isOpen,
        requests.filter(({ method }) => method === 'DELETE').map(({ path }) => path),
      ]).toEqual([false, ['/api/v1/device/remote-breach']]);
    });

    it('says nothing on the Computer after Leave', async () => {
      openBreach();
      await press(words.en.leave);
      await section();
      await settle();

      expect(screen.queryByText(words.en.ended)).toBeNull();
    });

    it.each(['en', 'it'] as const)(
      'that ended says so in %s on the Computer, still signed in',
      async (locale) => {
        const { breaches } = openBreach({ locale });
        await screen.findByRole('button', { name: words[locale].leave });
        breaches.end();
        showPageAgain();
        await screen.findByText(words[locale].ended);

        expect(await section(locale)).toBeTruthy();
      },
    );

    it('stays open to a hacker who has lost the skill', async () => {
      openBreach({ skills: ['hacking'] });

      expect(await screen.findByRole('button', { name: words.en.leave })).toBeTruthy();
    });

    it('that ends during a challenge leads to the Computer', async () => {
      openBreach({
        breaches: {
          nodes: [{ nodeId: 'inbox-rook', kind: 'inbox', label: 'rook@enemy', level: 2 }],
        },
        challenges: {},
        prepare: (_, challenges) =>
          challenges.interrupt('POST /:id/keys', { status: 401, code: 'errors.breachEnded' }),
      });
      fireEvent.click(await screen.findByText('rook@enemy'));
      await press(words.en.start);
      fireEvent.keyDown(await screen.findByRole('group', { name: 'Fictional terminal display' }), {
        key: 'a',
      });

      expect(await screen.findByText(words.en.ended, {}, { timeout: 5000 })).toBeTruthy();
    });

    it('that moves on to another network in another tab shows the list of that one', async () => {
      const { breaches } = openBreach({ breaches: { nodes: [openInbox] } });
      fireEvent.click(await screen.findByText('rook@enemy'));
      await waitFor(() => expect(screen.queryByRole('heading', { name: 'Nodes' })).toBeNull());
      breaches.breach('vault');
      showPageAgain();
      await screen.findAllByText('Vault Net');

      expect(await screen.findByRole('heading', { name: 'Nodes' })).toBeTruthy();
    });

    it('asks another network for nothing of the first one', async () => {
      const { breaches, requests } = openBreach({ breaches: { nodes: [openInbox] } });
      fireEvent.click(await screen.findByText('rook@enemy'));
      await waitFor(() => expect(screen.queryByRole('heading', { name: 'Nodes' })).toBeNull());
      await settle();
      const requestCount = requests.length;
      breaches.breach('vault');
      showPageAgain();
      await screen.findByRole('heading', { name: 'Nodes' });

      expect(
        requests.slice(requestCount).filter(({ path }) => path.includes(openInbox.nodeId)),
      ).toEqual([]);
    });

    it('closes when a hacking access replaces it in another tab', async () => {
      const { breaches } = openBreach();
      await screen.findByRole('button', { name: words.en.leave });
      breaches.start('public');
      showPageAgain();

      expect(await screen.findByText(words.en.ended)).toBeTruthy();
    });

    it('that is not there leads to the Computer', async () => {
      openPage({ page: 'remote-hacking' });

      expect(await screen.findByText(words.en.ended)).toBeTruthy();
    });

    it('lets the hacker close the message', async () => {
      openPage({ page: 'remote-hacking' });
      await screen.findByText(words.en.ended);
      await press(words.en.close);

      expect(screen.queryByText(words.en.ended)).toBeNull();
    });

    it('can be loaded again after a failure', async () => {
      openBreach({
        prepare: (breaches) =>
          breaches.interrupt('GET /hacking-session', { status: 500, code: 'errors.requestFailed' }),
      });
      await press('Retry');

      expect(await screen.findByRole('button', { name: words.en.leave })).toBeTruthy();
    });

    it.each(['en', 'it'] as const)(
      'lets the player back to the Computer after a failure, in %s',
      async (locale) => {
        openBreach({
          locale,
          prepare: (breaches) =>
            breaches.interrupt('GET /hacking-session', {
              status: 500,
              code: 'errors.requestFailed',
            }),
        });
        await press(words[locale].back);

        expect(await section(locale)).toBeTruthy();
      },
    );

    it('is entered again from the Computer while it is open', async () => {
      openPage({ breaches: { remoteSession: 'enemy' } });
      await press(words.en.goBack);

      expect(await screen.findByRole('button', { name: words.en.leave })).toBeTruthy();
    });

    it('cannot be hacked again while it is open', async () => {
      openPage({ breaches: { remoteSession: 'enemy' } });
      await screen.findByRole('button', { name: words.en.goBack });

      expect(screen.queryByRole('button', { name: words.en.hack })).toBeNull();
    });

    it('can be entered although its bridge is gone', async () => {
      openPage({
        breaches: { remoteSession: 'enemy' },
        prepare: (breaches) => breaches.removeBridge('enemy'),
      });

      expect(await screen.findByRole('button', { name: words.en.goBack })).toBeTruthy();
    });

    it('keeps what the session remembers, such as an open datapad', async () => {
      openPage();
      await press('Type access code');
      fireEvent.change(await screen.findByLabelText('Access code'), {
        target: { value: 'LOG123' },
      });
      await press('Open');
      await screen.findByRole('heading', { name: "Captain's log" });
      await hackEnemy();
      await press(words.en.leave);

      expect(await screen.findByRole('heading', { name: "Captain's log" })).toBeTruthy();
    });
  });
});
