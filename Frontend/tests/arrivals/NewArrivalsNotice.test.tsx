import { cleanup, fireEvent, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { FakeLiveUpdates } from '../../stories/fakeApi/fakeLiveUpdates';
import {
  mailboxFeature,
  mailboxPath,
  receivedMessage,
  type FakeMessage,
} from '../../stories/fakeApi/fakeMailbox';
import {
  FakeNews,
  newsFeature,
  newsNow,
  newsPath,
  newsStory,
  type FakeNewsStory,
} from '../../stories/fakeApi/fakeNews';
import {
  createWorld,
  mailboxPagePath,
  openApp,
  requestsTo,
  settle,
  type MailboxWorld,
} from '../mailbox/openMailbox';
import { controlTime, homePath, newsPagePath, passSeconds } from '../news/openNews';
import { removeAnimations, stubAnimations } from '../signedIn/openSignedIn';

interface Options {
  readonly messages?: readonly FakeMessage[];
  readonly stories?: readonly FakeNewsStory[];
  readonly hasInbox?: boolean;
  readonly locale?: string;
}

async function open({ messages = [], stories = [], hasInbox = true, locale = 'en' }: Options = {}) {
  const world = createWorld({
    messages,
    news: new FakeNews(stories, newsNow),
    features: hasInbox ? [mailboxFeature, newsFeature] : [newsFeature],
  });
  openApp(world, homePath, locale);
  await waitFor(() => expect(world.live.connections).toBe(1));
  await settle();
  return world;
}

function message(number: number, values: Partial<FakeMessage> = {}): FakeMessage {
  return receivedMessage({
    messageId: `message-${number}`,
    title: `Message ${number}`,
    sentAtUtc: new Date(Date.UTC(2026, 5, 1, 10, number)).toISOString(),
    ...values,
  });
}

function messages(from: number, count: number): readonly FakeMessage[] {
  return Array.from({ length: count }, (_, index) => message(from + index));
}

async function deliver(world: MailboxWorld, ...arriving: readonly FakeMessage[]) {
  arriving.forEach((one) => world.mailbox.deliver(one));
  world.live.signalInboxChanged();
  await settle();
}

async function publish(world: MailboxWorld, story: FakeNewsStory) {
  world.news.publish(story);
  await signalFeed(world.live);
}

async function edit(world: MailboxWorld, storyId: string) {
  world.news.edit(storyId, { body: 'Changed.' });
  await signalFeed(world.live);
}

async function signalFeed(live: FakeLiveUpdates) {
  live.signalFeedChanged();
  await settle();
}

async function onAnotherDevice(world: MailboxWorld, messageId: string, action: string) {
  await world.mailbox.answer(
    'POST',
    new URL(`http://localhost${mailboxPath}/inbox/${messageId}/${action}`),
    { requestId: 'request-1' },
  );
  world.live.signalInboxChanged();
  await settle();
}

/** What the player sees in the bar; `null` without a notice. */
function notice(): string | null {
  return document.querySelector('.bar-notice-box span')?.textContent ?? null;
}

function spoken(): string | null {
  return document.querySelector('.bar-notice [role="status"]')?.textContent ?? null;
}

async function close() {
  fireEvent.click(screen.getByRole('button', { name: /^(Close notice|Chiudi avviso)$/ }));
  await settle();
}

describe('New arrivals notice (SPEC-61)', () => {
  afterEach(() => {
    cleanup();
    removeAnimations();
    vi.useRealTimers();
    vi.unstubAllGlobals();
    window.localStorage.clear();
  });

  it('is not shown for what was unread at sign-in', async () => {
    await open({ messages: messages(1, 2), stories: [newsStory()] });

    expect(notice()).toBeNull();
  });

  it.each([
    { locale: 'en', text: '1 new unread news; 1 new unread message' },
    { locale: 'it', text: '1 nuova notizia non letta; 1 nuovo messaggio non letto' },
  ])('says "$text" in $locale for one of each', async ({ locale, text }) => {
    const world = await open({ locale });

    await publish(world, newsStory());
    await deliver(world, message(1));

    expect(notice()).toBe(text);
  });

  it.each([
    { locale: 'en', text: '2 new unread news; 2 new unread messages' },
    { locale: 'it', text: '2 nuove notizie non lette; 2 nuovi messaggi non letti' },
  ])('says "$text" in $locale for several', async ({ locale, text }) => {
    const world = await open({ locale });

    await publish(world, newsStory({ storyId: 'story-1' }));
    await publish(world, newsStory({ storyId: 'story-2' }));
    await deliver(world, ...messages(1, 2));

    expect(notice()).toBe(text);
  });

  it('names only the news when no message came in', async () => {
    const world = await open();

    await publish(world, newsStory());

    expect(notice()).toBe('1 new unread news');
  });

  it('names only the messages when no news came in', async () => {
    const world = await open({ messages: messages(1, 3) });

    await deliver(world, message(4));

    expect(notice()).toBe('1 new unread message');
  });

  it('says the same to screen readers', async () => {
    const world = await open();

    await deliver(world, message(1));

    expect(spoken()).toBe('1 new unread message');
  });

  it('counts more new messages than one inbox page holds', async () => {
    const world = await open({ messages: messages(1, 25) });

    await deliver(world, ...messages(26, 45));

    expect(notice()).toBe('45 new unread messages');
  });

  it('does not count older messages that move up when one is hidden', async () => {
    const world = await open({ messages: messages(1, 25) });

    await onAnotherDevice(world, 'message-25', 'hidden');

    expect(notice()).toBeNull();
  });

  it.each(['read', 'hidden'])('counts a message no more once it is %s', async (action) => {
    const world = await open();
    await deliver(world, ...messages(1, 2));

    await onAnotherDevice(world, 'message-1', action);

    expect(notice()).toBe('1 new unread message');
  });

  it('closes by itself once everything new is read', async () => {
    const world = await open();
    await deliver(world, message(1));

    await onAnotherDevice(world, 'message-1', 'read');

    expect(notice()).toBeNull();
  });

  it('counts a read story that was edited', async () => {
    const world = await open({ stories: [newsStory({ readVersion: 1 })] });

    await edit(world, 'story-fleet');

    expect(notice()).toBe('1 new unread news');
  });

  it('counts a story edited twice once', async () => {
    const world = await open({ stories: [newsStory({ readVersion: 1 })] });

    await edit(world, 'story-fleet');
    await edit(world, 'story-fleet');

    expect(notice()).toBe('1 new unread news');
  });

  it('counts a story no more once it is read', async () => {
    const world = await open();
    await publish(world, newsStory());

    world.news.answer('POST', `${newsPath}/story-fleet/read`, { version: 1 });
    await signalFeed(world.live);

    expect(notice()).toBeNull();
  });

  it('counts a story no more once it ends', async () => {
    const world = await open();
    await publish(world, newsStory());

    world.news.end('story-fleet');
    await signalFeed(world.live);

    expect(notice()).toBeNull();
  });

  it('does not count a scheduled story before its start', async () => {
    const world = await open();

    await publish(world, newsStory({ startsAtUtc: world.news.timeIn(600) }));

    expect(notice()).toBeNull();
  });

  it('counts a scheduled story when it starts', async () => {
    controlTime();
    const world = await open();
    await publish(world, newsStory({ startsAtUtc: world.news.timeIn(600) }));

    await passSeconds(602);

    expect(notice()).toBe('1 new unread news');
  });

  it('closes with ×', async () => {
    const world = await open();
    await publish(world, newsStory());
    await deliver(world, message(1));

    await close();

    expect(notice()).toBeNull();
  });

  it('starts both counts again after ×', async () => {
    const world = await open();
    await publish(world, newsStory({ storyId: 'story-1' }));
    await deliver(world, ...messages(1, 2));
    await close();

    await publish(world, newsStory({ storyId: 'story-2' }));
    await deliver(world, message(3));

    expect(notice()).toBe('1 new unread news; 1 new unread message');
  });

  it('counts a new edit after ×, though the story was still unread', async () => {
    const world = await open();
    await publish(world, newsStory());
    await close();

    await edit(world, 'story-fleet');

    expect(notice()).toBe('1 new unread news');
  });

  it('counts news for a character without an inbox', async () => {
    const world = await open({ hasInbox: false });

    await publish(world, newsStory());

    expect(notice()).toBe('1 new unread news');
  });

  it('counts messages of an inbox opened after sign-in, without a page change', async () => {
    const world = await open({ hasInbox: false });
    world.session = { ...world.session!, features: [mailboxFeature, newsFeature] };
    world.live.signalInboxChanged();
    await settle();

    await deliver(world, message(1));

    expect(notice()).toBe('1 new unread message');
  });

  it('does not count what an inbox opened after sign-in already held', async () => {
    const world = await open({ hasInbox: false, messages: messages(1, 2) });
    world.session = { ...world.session!, features: [mailboxFeature, newsFeature] };

    world.live.signalInboxChanged();
    await settle();

    expect(notice()).toBeNull();
  });

  it('reads the inbox once when it opens and once when the connection does', async () => {
    const world = await open();

    expect(requestsTo(world, 'GET', /\/mailbox\/inbox$/)).toHaveLength(2);
  });

  it('reads the inbox once more when the connection comes back by itself', async () => {
    const world = await open();
    const before = requestsTo(world, 'GET', /\/mailbox\/inbox$/).length;

    world.live.reconnect();
    await settle();

    expect(requestsTo(world, 'GET', /\/mailbox\/inbox$/)).toHaveLength(before + 1);
  });

  it('stays when the player opens another page', async () => {
    const world = await open();
    await deliver(world, message(1));

    world.navigate(newsPagePath);
    await settle();

    expect(notice()).toBe('1 new unread message');
  });

  it('counts what came in while the connection was down', async () => {
    const world = await open();
    world.live.goDown();
    world.mailbox.deliver(message(1));

    world.live.comeBack();

    await waitFor(() => expect(notice()).toBe('1 new unread message'));
  });

  it('is gone after a reload', async () => {
    const world = await open();
    await deliver(world, message(1));
    cleanup();

    openApp(world, homePath);
    await settle();

    expect(notice()).toBeNull();
  });

  it('is gone after sign-out', async () => {
    const world = await open();
    await deliver(world, message(1));

    fireEvent.click(screen.getByRole('button', { name: 'Sign out' }));
    await settle();

    expect(notice()).toBeNull();
  });

  it('never closes by itself with time', async () => {
    controlTime();
    const world = await open();
    await deliver(world, message(1));

    await passSeconds(3600);

    expect(notice()).toBe('1 new unread message');
  });

  it('tries a failed inbox read again by itself', async () => {
    controlTime();
    const world = await open({ hasInbox: true });
    world.mailbox.interrupt('GET /inbox', { status: 500, code: 'errors.requestFailed' });
    await deliver(world, message(1));

    await passSeconds(31);

    expect(notice()).toBe('1 new unread message');
  });

  it('drops the messages of an inbox that was closed', async () => {
    const world = await open();
    await deliver(world, message(1));
    const closed = { status: 409, code: 'errors.noSenderInbox' };
    world.mailbox.interrupt('GET', closed).interrupt('GET', closed);

    world.live.signalInboxChanged();
    await settle();

    expect(notice()).toBeNull();
  });

  it.each([homePath, mailboxPagePath, newsPagePath])('keeps one connection on %s', async (path) => {
    const world = await open();

    world.navigate(path);
    await settle();

    expect(world.live.connections).toBe(1);
  });

  it('does not animate a new number', async () => {
    const world = await open();
    const { animate, finishAll } = stubAnimations();
    await deliver(world, message(1));
    finishAll();
    animate.mockClear();

    await deliver(world, message(2));

    expect(animate).not.toHaveBeenCalled();
  });

  it('stays in sight, out of reach, while it shrinks', async () => {
    const world = await open();
    const { finishAll } = stubAnimations();
    await deliver(world, message(1));
    finishAll();
    await settle();

    await close();

    expect(document.querySelector('.bar-notice-box')?.hasAttribute('inert')).toBe(true);
  });

  it('goes at once with reduced motion', async () => {
    const world = await open();
    stubAnimations({ reducedMotion: true });
    await deliver(world, message(1));

    await close();

    expect(notice()).toBeNull();
  });
});
