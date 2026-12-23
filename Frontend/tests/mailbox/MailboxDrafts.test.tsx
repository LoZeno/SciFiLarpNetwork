import { act, cleanup, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { receivedMessage } from '../../stories/fakeApi/fakeMailbox';
import { chooseArea, openPane } from '../signedIn/openSignedIn';
import {
  createWorld,
  mailboxPagePath,
  openApp,
  openMailbox,
  press,
  settle,
  texts,
  valueOf,
  writeDraft,
  type MailboxWorld,
} from './openMailbox';

const late = receivedMessage({ messageId: 'message-late', title: 'Late news' });

/** Signs the character in again, as the sign-in screen would, so the mailbox can be opened once more. */
async function signInAgain() {
  await act(async () => {
    await fetch('http://localhost/api/v1/device/networks/n-public/sign-in', { method: 'POST' });
  });
}

/** Opens the mailbox again in a new session, and tells whether it still has a draft. */
async function hasDraftAfterComingBack(world: MailboxWorld): Promise<boolean> {
  await signInAgain();
  world.navigate(mailboxPagePath);
  const write = await screen.findByRole('button', {
    name: /^(Write message|Continue your message)$/,
  });
  return write.textContent === texts.continueDraft;
}

async function openWithDraft() {
  const world = await openMailbox();
  await writeDraft({ title: 'Secret plan' });
  return world;
}

describe('Unsent messages and live updates (WEBFORM-33)', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  describe('a draft', () => {
    it('survives a page change', async () => {
      await openWithDraft();
      openPane();
      chooseArea('Contacts');
      await screen.findByRole('button', { name: 'Add contact' });
      openPane();
      chooseArea('Messages');

      expect(await valueOf('Title')).toBe('Secret plan');
    });

    it('survives closing the panel', async () => {
      await openWithDraft();
      await press('Close');
      await press(texts.continueDraft);

      expect(await valueOf('Title')).toBe('Secret plan');
    });

    it('survives a lost connection while the session is valid', async () => {
      const world = await openWithDraft();
      world.live.goDown();
      await settle();
      world.live.comeBack();
      await settle(60);

      expect(await valueOf('Title')).toBe('Secret plan');
    });

    it('connects again after a lost connection while the session is valid', async () => {
      const world = await openWithDraft();
      world.live.goDown();
      await settle();
      world.live.comeBack();
      await settle(60);

      expect(world.live.connections).toBe(1);
    });

    it('is gone after a browser reload', async () => {
      const world = await openWithDraft();
      cleanup();
      openApp(world);

      expect(await screen.findByRole('button', { name: texts.write })).toBeDefined();
    });

    it('is never kept in browser storage', async () => {
      await openWithDraft();
      await settle();
      const stored = JSON.stringify([{ ...window.localStorage }, { ...window.sessionStorage }]);

      expect(stored.includes('Secret plan')).toBe(false);
    });

    it('is wiped on sign-out', async () => {
      const world = await openWithDraft();
      await press('Sign out');
      await screen.findByText('You have signed out.');

      expect(await hasDraftAfterComingBack(world)).toBe(false);
    });

    it('is wiped by the ended-session screen', async () => {
      const world = await openWithDraft();
      const session = world.session;
      world.session = null;
      world.live.close();
      await screen.findByText(texts.sessionEnded);
      world.session = session;

      expect(await hasDraftAfterComingBack(world)).toBe(false);
    });

    it('is wiped by opening sign-in', async () => {
      const world = await openWithDraft();
      world.navigate('/networks/public/sign-in');
      await screen.findByRole('button', { name: 'Scan access card' });

      expect(await hasDraftAfterComingBack(world)).toBe(false);
    });

    it('is wiped when the game day ends', async () => {
      const world = await openWithDraft();
      const session = world.session;
      world.session = null;
      openPane();
      chooseArea('Contacts');
      await screen.findByText(texts.sessionEnded);
      world.session = session;

      expect(await hasDraftAfterComingBack(world)).toBe(false);
    });

    it('is wiped when a session check is refused', async () => {
      const world = await openWithDraft();
      world.sessionError = { status: 403, code: 'errors.signInNotActive' };
      openPane();
      chooseArea('Contacts');
      await screen.findByRole('button', { name: 'Retry' });
      world.sessionError = null;
      await press('Retry');
      await screen.findByRole('button', { name: 'Add contact' });

      expect(await hasDraftAfterComingBack(world)).toBe(false);
    });
  });

  describe('live updates', () => {
    it('shows a new message when the inbox changes', async () => {
      const world = await openMailbox();
      await settle();
      world.mailbox.deliver(late);
      world.live.signalInboxChanged();

      expect(await screen.findByText('Late news')).toBeDefined();
    });

    it('updates the unread count when the inbox changes', async () => {
      const world = await openMailbox();
      await settle();
      world.mailbox.deliver(late);
      world.live.signalInboxChanged();

      expect(await screen.findByRole('link', { name: 'Inbox · 1 unread' })).toBeDefined();
    });

    it('shows a message sent while the connection was down, once it is back', async () => {
      const world = await openMailbox();
      await settle();
      world.live.goDown();
      world.mailbox.deliver(late);
      await settle();
      world.live.comeBack();

      expect(await screen.findByText('Late news')).toBeDefined();
    });

    it('shows a message sent while the first connection was opening, once it is open', async () => {
      const world = createWorld();
      world.live.holdStarts();
      openApp(world);
      await screen.findByRole('button', { name: texts.write });
      await settle();
      world.mailbox.deliver(late);
      await act(async () => world.live.releaseStarts());

      expect(await screen.findByText('Late news')).toBeDefined();
    });

    it('reads the inbox again after the connection came back by itself', async () => {
      const world = await openMailbox();
      await settle();
      world.mailbox.deliver(late);
      world.live.reconnect();

      expect(await screen.findByText('Late news')).toBeDefined();
    });

    it('shows the ended-session screen when the connection closes with the session', async () => {
      const world = await openMailbox();
      await settle();
      world.session = null;
      world.live.close();

      expect(await screen.findByText(texts.sessionEnded)).toBeDefined();
    });
  });
});
