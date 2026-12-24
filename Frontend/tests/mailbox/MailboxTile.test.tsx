import { cleanup, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  mailboxFeature,
  receivedMessage,
  type FakeMessage,
} from '../../stories/fakeApi/fakeMailbox';
import { createWorld, openApp, settle } from './openMailbox';

const homePath = '/networks/public/home';

function unread(count: number): readonly FakeMessage[] {
  return Array.from({ length: count }, (_, index) =>
    receivedMessage({ messageId: `message-${index}`, title: `News ${index}` }),
  );
}

/** Opens Home with the given messages and waits until the Messages tile shows its count. */
async function openHome(messages: readonly FakeMessage[], locale = 'en', title = 'Messages') {
  const world = createWorld({
    messages,
    locale,
    features: [{ ...mailboxFeature, title }],
  });
  openApp(world, homePath, locale);
  await screen.findByRole('heading', { name: 'Captain Kira' });
  return world;
}

describe('Messages tile on Home (WEBFORM-33, WEBFORM-38)', () => {
  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
    window.localStorage.clear();
  });

  it.each([
    { count: 3, locale: 'en', title: 'Messages', text: 'Messages: 3 unread' },
    { count: 1, locale: 'en', title: 'Messages', text: 'Messages: 1 unread' },
    { count: 0, locale: 'en', title: 'Messages', text: 'Messages: no unread' },
    { count: 3, locale: 'it', title: 'Messaggi', text: 'Messaggi: 3 da leggere' },
    { count: 0, locale: 'it', title: 'Messaggi', text: 'Messaggi: niente da leggere' },
  ])('shows "$text" with $count unread in $locale', async ({ count, locale, title, text }) => {
    await openHome(unread(count), locale, title);

    expect(await screen.findByRole('link', { name: text })).toBeDefined();
  });

  it('counts a message that arrives while Home is open', async () => {
    const world = await openHome(unread(1));
    await screen.findByRole('link', { name: 'Messages: 1 unread' });
    await settle();
    world.mailbox.deliver(receivedMessage({ messageId: 'message-late', title: 'Late news' }));
    world.live.signalInboxChanged();

    expect(await screen.findByRole('link', { name: 'Messages: 2 unread' })).toBeDefined();
  });

  it('leads to the mailbox', async () => {
    await openHome(unread(0));

    expect(
      (await screen.findByRole('link', { name: 'Messages: no unread' })).getAttribute('href'),
    ).toBe('/networks/public/mailbox');
  });
});
