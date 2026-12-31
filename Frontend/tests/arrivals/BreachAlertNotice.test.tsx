import { cleanup, fireEvent, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  breachAlert,
  breachAlertsFeature,
  FakeBreachAlerts,
  remoteAlert,
  type FakeBreachAlert,
} from '../../stories/fakeApi/fakeBreachAlerts';
import { mailboxFeature, receivedMessage } from '../../stories/fakeApi/fakeMailbox';
import { FakeNews, newsFeature, newsNow, newsStory } from '../../stories/fakeApi/fakeNews';
import {
  createWorld,
  openApp,
  requestsTo,
  settle,
  type MailboxWorld,
} from '../mailbox/openMailbox';
import { controlTime, homePath, passSeconds } from '../news/openNews';

async function open({
  alerts = [],
  locale = 'en',
  prepare = () => undefined,
}: {
  readonly alerts?: readonly FakeBreachAlert[];
  readonly locale?: string;
  readonly prepare?: (server: FakeBreachAlerts) => void;
} = {}): Promise<MailboxWorld> {
  const breachAlerts = new FakeBreachAlerts(alerts);
  prepare(breachAlerts);
  const world = createWorld({
    breachAlerts,
    news: new FakeNews([], newsNow),
    features: [mailboxFeature, newsFeature, breachAlertsFeature],
  });
  openApp(world, homePath, locale);
  await waitFor(() => expect(world.live.connections).toBe(1));
  await settle();
  return world;
}

async function raise(world: MailboxWorld, alert: FakeBreachAlert) {
  world.breachAlerts.raise(alert);
  world.live.signalAlertsChanged();
  await settle();
}

function notice(): string | null {
  return document.querySelector('.bar-notice-box span')?.textContent ?? null;
}

async function close() {
  fireEvent.click(screen.getByRole('button', { name: 'Close notice' }));
  await settle();
}

const oneAlert = 'Terminal Cargo bay 3 has been breached';

describe('Breach alerts in the notice (SPEC-70)', () => {
  afterEach(() => {
    cleanup();
    vi.useRealTimers();
    vi.unstubAllGlobals();
    window.localStorage.clear();
  });

  it.each([
    { locale: 'en', text: oneAlert },
    { locale: 'it', text: 'Il terminale Cargo bay 3 è stato violato' },
  ])('says "$text" in $locale as soon as the alert comes', async ({ locale, text }) => {
    const world = await open({ locale });

    await raise(world, breachAlert());

    expect(notice()).toBe(text);
  });

  it.each([
    { locale: 'en', text: 'Unidentified access' },
    { locale: 'it', text: 'Accesso non identificato' },
  ])('says "$text" in $locale for a remote breach', async ({ locale, text }) => {
    await open({ alerts: [remoteAlert()], locale });

    expect(notice()).toBe(text);
  });

  it.each([
    { locale: 'en', text: '2 breach alerts' },
    { locale: 'it', text: '2 avvisi di violazione' },
  ])('says "$text" in $locale for two', async ({ locale, text }) => {
    await open({ alerts: [breachAlert({ alertId: 'alert-2' }), breachAlert()], locale });

    expect(notice()).toBe(text);
  });

  it('keeps a terminal name with a pattern of the browser as it is', async () => {
    await open({ alerts: [breachAlert({ terminalName: "Bay $& $'" })] });

    expect(notice()).toBe("Terminal Bay $& $' has been breached");
  });

  it('shows at sign-in what came before', async () => {
    await open({ alerts: [breachAlert()] });

    expect(notice()).toBe(oneAlert);
  });

  it('does not show an alert that was seen before', async () => {
    await open({ alerts: [breachAlert({ isNew: false })] });

    expect(notice()).toBeNull();
  });

  it('puts alerts before news and messages', async () => {
    const world = await open({ alerts: [breachAlert()] });
    world.news.publish(newsStory());
    world.mailbox.deliver(receivedMessage());
    world.live.signalFeedChanged();
    world.live.signalInboxChanged();
    await settle();

    expect(notice()).toBe(`${oneAlert}; 1 new unread news; 1 new unread message`);
  });

  it('closes with ×', async () => {
    await open({ alerts: [breachAlert()] });

    await close();

    expect(notice()).toBeNull();
  });

  it('tells the server that the closed alert was seen', async () => {
    const world = await open({ alerts: [breachAlert()] });

    await close();

    expect(world.breachAlerts.isNew('alert-1')).toBe(false);
  });

  it('asks the server for nothing when it closes without an alert', async () => {
    const world = await open();
    world.mailbox.deliver(receivedMessage());
    world.live.signalInboxChanged();
    await settle();

    await close();

    expect(requestsTo(world, 'POST', /\/breach-alerts\/seen$/)).toHaveLength(0);
  });

  it('stays closed when the server could not be told', async () => {
    const world = await open({
      alerts: [breachAlert()],
      prepare: (server) => server.interrupt('POST /seen', 'requestLost'),
    });
    await close();

    world.live.signalAlertsChanged();
    await settle();

    expect(notice()).toBeNull();
  });

  it('opens again for the next alert, and counts only that one', async () => {
    const world = await open({ alerts: [breachAlert()] });
    await close();

    await raise(world, breachAlert({ alertId: 'alert-2', terminalName: 'Bridge' }));

    expect(notice()).toBe('Terminal Bridge has been breached');
  });

  it('goes when the alert is seen on another device', async () => {
    const world = await open({ alerts: [breachAlert()] });

    world.breachAlerts.seeElsewhere();
    world.live.signalAlertsChanged();
    await settle();

    expect(notice()).toBeNull();
  });

  it('tries a failed read again by itself', async () => {
    controlTime();
    const failure = { status: 500, code: 'errors.requestFailed' };
    await open({
      alerts: [breachAlert()],
      prepare: (server) => server.interrupt('GET', failure).interrupt('GET', failure),
    });

    await passSeconds(31);

    expect(notice()).toBe(oneAlert);
  });
});
