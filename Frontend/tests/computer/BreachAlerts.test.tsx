import { act, cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { AppRouter } from '../../src/app/AppRouter';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import { LiveUpdatesContext } from '../../src/liveUpdates/liveUpdates';
import {
  breachAlert,
  breachAlertsFeature,
  FakeBreachAlerts,
  finding,
  remoteAlert,
  type FakeBreachAlert,
} from '../../stories/fakeApi/fakeBreachAlerts';
import { computerFeature, FakeEncryption } from '../../stories/fakeApi/fakeEncryption';
import {
  FakeHackingChallenges,
  type FakeHackingChallengesOptions,
} from '../../stories/fakeApi/fakeHackingChallenges';
import { FakeLiveUpdates } from '../../stories/fakeApi/fakeLiveUpdates';
import { DataMemoryRouter } from '../../stories/support/DataMemoryRouter';
import { stubDeviceServer, type RecordedRequest } from '../device/deviceTestServer';
import { press, type TestLocale } from '../identification/cardPage';

const nothingLeft = { status: 409, code: 'errors.nothingToTrack' } as const;

interface World {
  readonly alerts: FakeBreachAlerts;
  readonly live: FakeLiveUpdates;
  readonly requests: readonly RecordedRequest[];
}

function openPage({
  alerts = [breachAlert()],
  challenges = {},
  locale = 'en',
  isDefender = true,
  prepare = () => undefined,
}: {
  readonly alerts?: readonly FakeBreachAlert[];
  readonly challenges?: FakeHackingChallengesOptions;
  readonly locale?: TestLocale;
  readonly isDefender?: boolean;
  readonly prepare?: (alerts: FakeBreachAlerts, challenges: FakeHackingChallenges) => void;
} = {}): World {
  window.localStorage.setItem('scifi-larp-network.locale', locale);
  const breachAlerts = new FakeBreachAlerts(alerts);
  const hackingChallenges = new FakeHackingChallenges({ requiredHits: 1, ...challenges });
  hackingChallenges.whenOpened((targetId) => breachAlerts.track(targetId));
  hackingChallenges.whenFailed((targetId, seconds) => breachAlerts.coolDown(targetId, seconds));
  prepare(breachAlerts, hackingChallenges);
  const live = new FakeLiveUpdates();
  const requests = stubDeviceServer({
    registered: true,
    deviceNetworks: [{ networkId: 'n-public', code: 'public', name: 'Public Net', theme: 'blue' }],
    session: {
      title: null,
      name: 'Kira',
      networkCode: 'public',
      features: [computerFeature, ...(isDefender ? [breachAlertsFeature] : [])],
    },
    encryption: new FakeEncryption({ skills: [isDefender ? 'cybersecurity' : 'hacking'] }),
    breachAlerts,
    hackingChallenges,
  });
  render(
    <LocaleProvider>
      <LiveUpdatesContext value={live}>
        <DataMemoryRouter initialEntries={['/networks/public/computer']}>
          <AppRouter />
        </DataMemoryRouter>
      </LiveUpdatesContext>
    </LocaleProvider>,
  );
  return { alerts: breachAlerts, live, requests };
}

async function section(title = 'Breach alerts') {
  return within(await screen.findByRole('region', { name: title }));
}

async function rows(title?: string) {
  const list = await (await section(title)).findByRole('list', { name: title ?? 'Breach alerts' });
  return [...list.children].map((row) => within(row as HTMLElement));
}

async function openedPage(options: Parameters<typeof openPage>[0] = {}): Promise<World> {
  const world = openPage(options);
  await rows(options.locale === 'it' ? 'Avvisi di violazione' : undefined);
  return world;
}

/** Starts tracking with this button, and types the one hit the challenge needs. */
async function win(button = 'Track') {
  await press(button);
  await press('Start');
  const terminal = await screen.findByRole('group', { name: 'Fictional terminal display' });
  fireEvent.keyDown(terminal, { key: 'a' });
}

async function track(button = 'Track') {
  await win(button);
  await screen.findByRole('heading', { name: 'TRACE COMPLETE' }, { timeout: 5_000 });
  await press('Close');
  await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull());
}

/** Gives up the tracking of the newest alert. */
async function fail(button: string) {
  fireEvent.click((await rows())[0]!.getByRole('button', { name: button }));
  await press('Start');
  await screen.findByRole('group', { name: 'Fictional terminal display' });
  await press('Give up');
  const question = await screen.findByText('Give up? It counts as a failure.');
  const dialog = question.closest<HTMLElement>('[role="dialog"], [role="alertdialog"]')!;
  fireEvent.click(within(dialog).getByRole('button', { name: 'Give up' }));
  await screen.findByRole('heading', { name: 'TRACE LOST' });
  await press('Close');
  await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull());
}

function startOf({ requests }: World) {
  return requests.find(
    ({ method, path }) => method === 'POST' && path.endsWith('/hacking-challenges'),
  )?.body;
}

describe('Breach alerts on the Computer screen (SPEC-70)', () => {
  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
    window.localStorage.clear();
  });

  it.each([
    { locale: 'en', title: 'Breach alerts', text: 'Terminal Cargo bay 3 has been breached' },
    {
      locale: 'it',
      title: 'Avvisi di violazione',
      text: 'Il terminale Cargo bay 3 è stato violato',
    },
  ] as const)('shows "$text" in $locale', async ({ locale, title, text }) => {
    openPage({ locale });

    const [row] = await rows(title);

    expect(row!.getByRole('heading', { name: text })).toBeTruthy();
  });

  it('is not there for a character without Access Cybersecurity', async () => {
    openPage({ isDefender: false });
    await screen.findByRole('heading', { name: 'Hack a datapad' });

    expect(screen.queryByRole('region', { name: 'Breach alerts' })).toBeNull();
  });

  it('says so when there is no alert', async () => {
    openPage({ alerts: [] });

    expect(await (await section()).findByText('No breach alerts.')).toBeTruthy();
  });

  it('shows the alerts in the order of the server', async () => {
    openPage({
      alerts: [breachAlert({ alertId: 'alert-2', terminalName: 'Bridge' }), breachAlert()],
    });

    const headings = (await rows()).map((row) => row.getByRole('heading').textContent);

    expect(headings).toEqual([
      'Terminal Bridge has been breached',
      'Terminal Cargo bay 3 has been breached',
    ]);
  });

  it('tells the server that the new alerts were seen', async () => {
    const { alerts } = await openedPage();

    await waitFor(() => expect(alerts.isNew('alert-1')).toBe(false));
  });

  it('keeps marking an alert as new after the list is read again', async () => {
    const { alerts, live } = await openedPage();
    await waitFor(() => expect(alerts.isNew('alert-1')).toBe(false));

    act(() => live.signalAlertsChanged());
    await waitFor(() => expect(document.querySelector('.bar-notice-box')).toBeNull());

    expect((await rows())[0]!.getByText('New')).toBeTruthy();
  });

  it('does not mark an alert that was seen before', async () => {
    await openedPage({ alerts: [breachAlert({ isNew: false })] });

    expect((await rows())[0]!.queryByText('New')).toBeNull();
  });

  it('shows an alert that comes while the page is open, without marking it as seen', async () => {
    const { alerts, live } = await openedPage({ alerts: [breachAlert({ isNew: false })] });
    await waitFor(() => expect(live.connections).toBe(1));

    alerts.raise(breachAlert({ alertId: 'alert-2', terminalName: 'Bridge' }));
    act(() => live.signalAlertsChanged());
    await (await section()).findByRole('heading', { name: 'Terminal Bridge has been breached' });

    expect(alerts.isNew('alert-2')).toBe(true);
  });

  it('tracks what was hacked, without a plug', async () => {
    const world = await openedPage({ alerts: [breachAlert({ traces: [finding()] })] });

    await track();

    expect(startOf(world)).toMatchObject({
      target: 'trackedHacker',
      targetId: 'alert-1',
      plugCode: '',
    });
  });

  it('offers no field for a plug', async () => {
    await openedPage();

    await press('Track');
    await screen.findByRole('button', { name: 'Start' });

    expect(screen.queryByLabelText('Plug code')).toBeNull();
  });

  it('shows what a win found', async () => {
    await openedPage({ alerts: [breachAlert({ traces: [finding()] })] });

    await track();

    expect(await screen.findByText('Dock codes')).toBeTruthy();
  });

  it.each([
    { target: 'inbox', kind: 'Inbox' },
    { target: 'storage', kind: 'Storage' },
    { target: 'message', kind: 'Message' },
    { target: 'personalFolder', kind: 'Personal folder' },
    { target: 'personalFile', kind: 'Personal file' },
    { target: 'newsStory', kind: 'News story' },
    { target: 'plantedStory', kind: 'Planted news story' },
  ])('names a found $target "$kind"', async ({ target, kind }) => {
    await openedPage({ alerts: [breachAlert({ findings: [finding({ target })] })] });

    expect((await rows())[0]!.getByText(kind)).toBeTruthy();
  });

  it('says where a found thing is', async () => {
    await openedPage({ alerts: [breachAlert({ findings: [finding()] })] });

    expect((await rows())[0]!.getByText('In #raven@public')).toBeTruthy();
  });

  it('says no place for a found story', async () => {
    await openedPage({
      alerts: [
        breachAlert({
          findings: [finding({ target: 'newsStory', nodeLabel: null, name: 'Raid' })],
        }),
      ],
    });

    expect((await rows())[0]!.queryByText(/^In /)).toBeNull();
  });

  it.each([
    { locale: 'en', title: 'Breach alerts', words: ['opened', 'an attachment was copied'] },
    {
      locale: 'it',
      title: 'Avvisi di violazione',
      words: ['apertura', 'è stato copiato un allegato'],
    },
  ] as const)('says in $locale what was done to it', async ({ locale, title, words }) => {
    const lastAtUtc = '2026-06-01T10:20:00Z';
    await openedPage({
      locale,
      alerts: [
        breachAlert({
          findings: [
            finding({
              actions: [
                { action: 'opened', lastAtUtc },
                { action: 'attachmentCopied', lastAtUtc },
              ],
            }),
          ],
        }),
      ],
    });
    const actions = (await rows(title))[0]!
      .getAllByRole('listitem')
      .map((item) => item.textContent.split(':')[0]);

    expect(actions.slice(1)).toEqual(words);
  });

  it('offers no origin for a breach that was not remote', async () => {
    await openedPage();

    expect(screen.queryByRole('button', { name: 'Track the origin of the hack' })).toBeNull();
  });

  it.each([
    {
      locale: 'en',
      title: 'Breach alerts',
      choices: ['Track what was hacked', 'Track the origin of the hack'],
    },
    {
      locale: 'it',
      title: 'Avvisi di violazione',
      choices: ['Traccia cosa è stato violato', "Traccia l'origine dell'attacco"],
    },
  ] as const)('offers both choices in $locale for a remote breach', async (expected) => {
    await openedPage({ alerts: [remoteAlert()], locale: expected.locale });
    const [row] = await rows(expected.title);

    expect(row!.getAllByRole('button').map(({ textContent }) => textContent)).toEqual(
      expected.choices,
    );
  });

  it('shows the origin once it is found', async () => {
    await openedPage({ alerts: [remoteAlert()] });

    await track('Track the origin of the hack');

    expect(await screen.findByText('Origin: Hangar 7')).toBeTruthy();
  });

  it('says that nothing is left, with no game and no other try', async () => {
    await openedPage({ prepare: (_alerts, server) => server.interrupt('POST', nothingLeft) });

    await press('Track');
    await press('Start');
    const dialog = within(await screen.findByRole('dialog'));
    await dialog.findByText('Nothing more to find.');

    expect(dialog.getAllByRole('button').map(({ textContent }) => textContent)).toEqual(['Close']);
  });

  it('says the same when a colleague found the last thing during the game', async () => {
    await openedPage({
      prepare: (_alerts, server) => server.interrupt('POST /:id/keys', nothingLeft),
    });

    await win();

    expect(await screen.findByText('Nothing more to find.')).toBeTruthy();
  });

  it('blocks both choices of every alert about the hacker after a failure', async () => {
    await openedPage({
      alerts: [remoteAlert({ alertId: 'alert-2', originTargetId: 'origin-2' }), remoteAlert()],
    });

    await fail('Track what was hacked');
    await screen.findAllByRole('timer');

    expect(
      screen
        .getAllByRole<HTMLButtonElement>('button', { name: /^Track / })
        .map(({ disabled }) => disabled),
    ).toEqual([true, true, true, true]);
  });

  it('shows how long a failure still blocks tracking', async () => {
    await openedPage({ alerts: [breachAlert({ cooldownSeconds: 40 })] });

    expect((await rows())[0]!.getByRole('timer').textContent).toMatch(/^You can try again in /);
  });

  it('offers tracking again once the wait is over', async () => {
    await openedPage({ alerts: [breachAlert({ cooldownSeconds: 1 })] });
    const button = (await rows())[0]!.getByRole<HTMLButtonElement>('button', { name: 'Track' });

    await waitFor(() => expect(button.disabled).toBe(false), { timeout: 3_000 });
  });

  it('offers to go on with a tracking challenge that still runs', async () => {
    await openedPage({
      challenges: { running: { target: 'trackedHacker', targetId: 'alert-1' } },
    });

    expect(
      await screen.findByText(
        'A challenge is still running: Terminal Cargo bay 3 has been breached.',
      ),
    ).toBeTruthy();
  });

  it('does not offer to go on with a challenge of another page', async () => {
    const world = await openedPage({
      challenges: { running: { target: 'inbox', targetId: 'node-1' } },
    });
    await waitFor(() =>
      expect(world.requests.some(({ path }) => path.endsWith('/hacking-challenges'))).toBe(true),
    );

    expect(screen.queryByRole('button', { name: 'Continue' })).toBeNull();
  });

  it('offers to try again when the alerts cannot be read', async () => {
    const failure = { status: 500, code: 'errors.requestFailed' };
    openPage({
      prepare: (alerts) =>
        Array.from({ length: 4 }).forEach(() => alerts.interrupt('GET', failure)),
    });

    expect(await (await section()).findByRole('button', { name: 'Retry' })).toBeTruthy();
  });
});
