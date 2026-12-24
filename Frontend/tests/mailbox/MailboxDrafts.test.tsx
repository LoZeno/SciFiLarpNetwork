import { act, cleanup, fireEvent, screen, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { successNoticeDurationMs } from '../../src/hud/SuccessNotice';
import { receivedMessage, type FakeMessage } from '../../stories/fakeApi/fakeMailbox';
import { chooseArea, openPane } from '../signedIn/openSignedIn';
import {
  createWorld,
  follow,
  mailboxPagePath,
  openApp,
  openMailbox,
  openMessage,
  press,
  requestsTo,
  sends,
  settle,
  texts,
  type,
  valueOf,
  writeDraft,
  type MailboxWorld,
} from './openMailbox';

const notSent = 'Your message was not sent. Press Continue your message to see why.';
const maybeNotSent = 'Your message may not have been sent. Press Continue your message to check.';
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

  describe('the reload warning', () => {
    /** Whether the browser would warn before a reload or a closed tab. */
    function warnsOnReload(): boolean {
      const event = new Event('beforeunload', { cancelable: true });
      window.dispatchEvent(event);
      return event.defaultPrevented;
    }

    it('is on while the panel is open', async () => {
      await openWithDraft();

      expect(warnsOnReload()).toBe(true);
    });

    it('stays on with the panel closed', async () => {
      await openWithDraft();
      await press('Close');
      await settle();

      expect(warnsOnReload()).toBe(true);
    });

    it('stays on another page', async () => {
      await openWithDraft();
      openPane();
      chooseArea('Contacts');
      await screen.findByRole('button', { name: 'Add contact' });

      expect(warnsOnReload()).toBe(true);
    });

    it('is off once the message is sent', async () => {
      await openWithDraft();
      await press('Send');
      await screen.findByText('Your message was sent.');

      expect(warnsOnReload()).toBe(false);
    });

    it('is off for a reply the player did not change', async () => {
      await openMailbox({ messages: [receivedMessage()] });
      await openMessage('Supply run');
      await press('Reply');
      await screen.findByRole('heading', { name: 'Reply to message' });
      await press('Close');
      await settle();

      expect(warnsOnReload()).toBe(false);
    });

    it('is off once the message is discarded', async () => {
      await openWithDraft();
      await press('Discard message');
      await settle();

      expect(warnsOnReload()).toBe(false);
    });
  });

  describe('a send still waiting for its answer', () => {
    async function sendHeld(messages: readonly FakeMessage[] = []) {
      const world = await openMailbox({ messages });
      await writeDraft({ title: 'Secret plan' });
      const release = world.mailbox.holdAnswer('POST /sent');
      await press('Send');
      await settle();
      return { world, release };
    }

    /** Escape, as Close waits for the answer. */
    async function dismissPanel() {
      fireEvent.keyDown(document.body, { key: 'Escape' });
      await settle();
    }

    async function leaveAndComeBack() {
      openPane();
      chooseArea('Contacts');
      await screen.findByRole('button', { name: 'Add contact' });
      openPane();
      chooseArea('Messages');
      // The panel is open again in front of the list.
      await screen.findByRole('heading', { name: 'New message' });
    }

    async function answer(release: () => void) {
      await act(async () => release());
      await settle();
    }

    it('still waits when the player changes page and comes back', async () => {
      await sendHeld();
      await leaveAndComeBack();

      expect(
        (await screen.findByRole<HTMLButtonElement>('button', { name: 'Send' })).disabled,
      ).toBe(true);
    });

    it('clears the draft on a page shown after it was sent', async () => {
      const { release } = await sendHeld();
      await leaveAndComeBack();
      await answer(release);

      expect(await screen.findByRole('button', { name: texts.write })).toBeDefined();
    });

    it('is confirmed on a page shown after it was sent', async () => {
      const { release } = await sendHeld();
      await leaveAndComeBack();
      await answer(release);

      expect(await screen.findByText('Your message was sent.')).toBeDefined();
    });

    it('goes out once when the player changes page meanwhile', async () => {
      const { world, release } = await sendHeld();
      await leaveAndComeBack();
      await answer(release);
      // A player who still saw the message unsent would press Send again.
      const send = screen.queryByRole<HTMLButtonElement>('button', { name: 'Send' });
      if (send?.disabled === false) {
        fireEvent.click(send);
        await settle();
      }

      expect(sends(world)).toHaveLength(1);
    });

    describe('answered after the player opened another view', () => {
      async function sendThenOpenSent() {
        const { release } = await sendHeld();
        await dismissPanel();
        await follow('Sent');
        await answer(release);
      }

      it('confirms it in the view the player is in', async () => {
        await sendThenOpenSent();

        expect(await screen.findByText('Your message was sent.')).toBeDefined();
      });

      it('does not confirm it again back in the first view', async () => {
        await sendThenOpenSent();
        await follow('Inbox');
        await settle();

        expect(screen.queryByText('Your message was sent.')).toBeNull();
      });
    });

    it('keeps the draft closed and unchangeable when the panel is opened again', async () => {
      await sendHeld();
      await dismissPanel();
      await press(texts.continueDraft);

      expect(screen.getByLabelText<HTMLInputElement>('Title', { selector: 'input' }).disabled).toBe(
        true,
      );
    });

    describe('and then refused', () => {
      async function refuseHeld() {
        const world = await openMailbox();
        await writeDraft({ title: 'Secret plan' });
        world.mailbox.interrupt('POST /sent', { status: 404, code: 'errors.notFound' });
        const release = world.mailbox.holdAnswer('POST /sent');
        await press('Send');
        await settle();
        return release;
      }

      it('says why in the panel opened again after a dismiss', async () => {
        const release = await refuseHeld();
        await dismissPanel();
        await answer(release);
        await press(texts.continueDraft);

        expect(
          await screen.findByText('The requested information could not be found.'),
        ).toBeDefined();
      });

      it('says why in the panel shown again after a page change', async () => {
        const release = await refuseHeld();
        await leaveAndComeBack();
        await answer(release);

        expect(
          await screen.findByText('The requested information could not be found.'),
        ).toBeDefined();
      });

      describe('after a dismiss', () => {
        afterEach(() => {
          vi.useRealTimers();
        });

        async function refuseDismissed() {
          const release = await refuseHeld();
          await dismissPanel();
          await answer(release);
        }

        it('says so on the list', async () => {
          await refuseDismissed();

          expect(await screen.findByText(notSent)).toBeDefined();
        });

        it('keeps saying so longer than a success notice stays', async () => {
          vi.useFakeTimers({ shouldAdvanceTime: true });
          await refuseDismissed();
          await act(async () => {
            await vi.advanceTimersByTimeAsync(successNoticeDurationMs * 2);
          });

          expect(screen.getByText(notSent)).toBeDefined();
        });

        it('stops saying so once the panel is opened again', async () => {
          await refuseDismissed();
          await press(texts.continueDraft);
          await press('Close');
          await settle();

          expect(screen.queryByText(notSent)).toBeNull();
        });

        it('stops saying so when the player closes the notice', async () => {
          await refuseDismissed();
          const notice = (await screen.findByText(notSent)).closest('section')!;
          fireEvent.click(within(notice).getByRole('button', { name: 'Close' }));
          await settle();

          expect(screen.queryByText(notSent)).toBeNull();
        });

        it('says so inside the message the reply was written from', async () => {
          const world = await openMailbox({ messages: [receivedMessage()] });
          await openMessage('Supply run');
          await press('Reply');
          type('Text', 'On my way.');
          world.mailbox.interrupt('POST /sent', { status: 404, code: 'errors.notFound' });
          const release = world.mailbox.holdAnswer('POST /sent');
          await press('Send');
          await settle();
          await dismissPanel();
          await answer(release);

          expect(
            within(screen.getByRole('dialog', { name: 'Messages' })).getByText(notSent),
          ).toBeDefined();
        });
      });

      it('says so on a page shown after it, once the panel there is dismissed', async () => {
        const release = await refuseHeld();
        await leaveAndComeBack();
        await dismissPanel();
        await answer(release);

        expect(await screen.findByText(notSent)).toBeDefined();
      });

      it('does not say so after a server failure, as the message may have gone out', async () => {
        const world = await openMailbox();
        await writeDraft({ title: 'Secret plan' });
        world.mailbox.interrupt('POST /sent', { status: 503, code: 'errors.requestFailed' });
        const release = world.mailbox.holdAnswer('POST /sent');
        await press('Send');
        await settle();
        await dismissPanel();
        await answer(release);

        expect(screen.queryByText(notSent)).toBeNull();
      });

      it('says it may not have been sent after a server failure', async () => {
        const world = await openMailbox();
        await writeDraft({ title: 'Secret plan' });
        world.mailbox.interrupt('POST /sent', { status: 503, code: 'errors.requestFailed' });
        const release = world.mailbox.holdAnswer('POST /sent');
        await press('Send');
        await settle();
        await dismissPanel();
        await answer(release);

        expect(await screen.findByText(maybeNotSent)).toBeDefined();
      });

      it('says it may not have been sent when a retry is held back as already sent', async () => {
        const world = await openMailbox();
        world.mailbox.interrupt('POST /sent', 'answerLost');
        await writeDraft({ title: 'Secret plan' });
        await press('Send');
        await screen.findByText('The request could not be completed.');
        const release = world.mailbox.holdAnswer('POST /closed-requests');
        await press('Send');
        await settle();
        await dismissPanel();
        await answer(release);

        expect(await screen.findByText(maybeNotSent)).toBeDefined();
      });

      it('does not say so on the list when the panel was open', async () => {
        const release = await refuseHeld();
        await answer(release);
        await press('Close');
        await settle();

        expect(screen.queryByText(notSent)).toBeNull();
      });
    });

    it('leaves a reply written meanwhile in place', async () => {
      const { release } = await sendHeld([receivedMessage()]);
      await dismissPanel();
      await openMessage('Supply run');
      await press('Reply');
      await screen.findByText('You have an unsent message. Discard it and write the reply?');
      fireEvent.click(
        within(screen.getAllByRole('dialog').at(-1)!).getByRole('button', {
          name: 'Discard message',
        }),
      );
      await screen.findByRole('heading', { name: 'Reply to message' });
      await answer(release);

      expect(await screen.findByRole('heading', { name: 'Reply to message' })).toBeDefined();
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

    it('keeps the messages in view when the read after a signal fails', async () => {
      const world = await openMailbox({ messages: [receivedMessage()] });
      await screen.findByText('Supply run');
      world.mailbox.interrupt('GET /inbox', { status: 503, code: 'errors.requestFailed' });
      world.live.signalInboxChanged();
      await screen.findByRole('button', { name: 'Retry' });

      expect(screen.getByText('Supply run')).toBeDefined();
    });

    it('reads the mailbox again too on the Retry of a failed list read', async () => {
      const world = await openMailbox({ messages: [receivedMessage()] });
      await screen.findByText('Supply run');
      world.mailbox.interrupt('GET /inbox', { status: 503, code: 'errors.requestFailed' });
      world.live.signalInboxChanged();
      await screen.findByRole('button', { name: 'Retry' });
      await settle();
      const before = requestsTo(world, 'GET', /\/mailbox$/).length;
      await press('Retry');
      await settle();

      expect(requestsTo(world, 'GET', /\/mailbox$/).length).toBeGreaterThan(before);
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
