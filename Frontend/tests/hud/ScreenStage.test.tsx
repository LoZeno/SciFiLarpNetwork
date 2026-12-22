import { act, cleanup, fireEvent, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
  focusedText,
  goInHistory,
  openApp,
  openHome,
  press,
  removeAnimations,
  settle,
  stubAnimations,
} from '../signedIn/openSignedIn';

const twoNetworks = {
  deviceNetworks: [
    { networkId: 'n-public', code: 'public', name: 'Public Net', theme: 'blue' },
    { networkId: 'n-alpha', code: 'alpha', name: 'Alpha Group', theme: 'red' },
  ],
};

async function openSelection() {
  const requests = openApp('/networks', twoNetworks);
  await screen.findByRole('link', { name: 'Alpha Group' });
  return requests;
}

function chooseAlpha() {
  fireEvent.click(screen.getByRole('link', { name: 'Alpha Group' }));
}

async function openSignIn() {
  openApp('/networks/public/sign-in', twoNetworks);
  await screen.findByRole('button', { name: 'Scan access card' });
}

/** Animations of one element's height, as the keyframes' heights. */
function heightChanges(animate: ReturnType<typeof stubAnimations>['animate']): string[][] {
  return (animate.mock.calls as unknown as [Keyframe[]][])
    .map(([frames]) => frames.map(({ height }) => String(height)))
    .filter(([height]) => height !== 'undefined');
}

describe('Screens before sign-in (SPEC-58)', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    removeAnimations();
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  it('shows the network selection until its panels have collapsed', async () => {
    stubAnimations();
    await openSelection();
    chooseAlpha();
    await settle();

    expect(screen.getByRole('heading', { name: 'Choose a network' })).toBeDefined();
  });

  it('opens the network while the selection collapses', async () => {
    stubAnimations();
    const requests = await openSelection();
    chooseAlpha();
    await settle();

    expect(requests.map(({ path }) => path)).toContain('/api/v1/device/networks/n-alpha');
  });

  it('shows the sign-in screen once the selection has collapsed', async () => {
    const { finishAll } = stubAnimations();
    await openSelection();
    chooseAlpha();
    finishAll();

    expect(await screen.findByRole('button', { name: 'Scan access card' })).toBeDefined();
  });

  it('changes at once with reduced motion', async () => {
    const { animate } = stubAnimations({ reducedMotion: true });
    await openSelection();
    chooseAlpha();
    await screen.findByRole('button', { name: 'Scan access card' });

    expect(animate).not.toHaveBeenCalled();
  });

  it('lights up the background of a newly chosen network', async () => {
    await openSelection();
    chooseAlpha();
    await screen.findByRole('button', { name: 'Scan access card' });

    expect(document.querySelector('.screen-of-new-place')).not.toBeNull();
  });

  it('keeps the background as it is between two screens of one network', async () => {
    await openSignIn();
    fireEvent.click(screen.getByRole('link', { name: 'Create sign-in credentials' }));
    await screen.findByRole('heading', { name: 'Create sign-in credentials' });

    expect(document.querySelector('.screen-of-new-place')).toBeNull();
  });

  it('leads the focus to the heading of the new screen', async () => {
    await openSelection();
    chooseAlpha();
    await screen.findByRole('button', { name: 'Scan access card' });

    expect(focusedText()).toBe('Sign in');
  });

  it('leaves the focus alone on the first screen', async () => {
    await openSelection();

    expect(document.activeElement).toBe(document.body);
  });

  it("keeps the network's look while the next screen reads the networks again", async () => {
    await openSignIn();
    fireEvent.click(screen.getByRole('link', { name: 'Create sign-in credentials' }));

    expect(screen.getByRole('heading', { name: 'Public Net' })).toBeDefined();
  });

  it('shows the sign-in screen without waiting when the character signs out', async () => {
    stubAnimations();
    await openHome();
    await press('Sign out');

    expect(await screen.findByText('You have signed out.')).toBeDefined();
  });

  it.each(['Scan access card', 'Type access code', 'Use username and password'])(
    'unrolls the part that takes the place of "%s"',
    async (button) => {
      const { animate } = stubAnimations();
      vi.spyOn(HTMLElement.prototype, 'offsetHeight', 'get').mockImplementation(function (
        this: HTMLElement,
      ) {
        return this.querySelector('form, video') === null ? 44 : 200;
      });
      await openSignIn();
      await press(button);

      expect(heightChanges(animate)).toEqual([['44px', '200px']]);
    },
  );

  it('shrinks the fields back into their button when the player chooses the others', async () => {
    const { animate } = stubAnimations();
    vi.spyOn(HTMLElement.prototype, 'offsetHeight', 'get').mockImplementation(function (
      this: HTMLElement,
    ) {
      return this.querySelector('form') === null ? 44 : 200;
    });
    await openSignIn();
    await press('Type access code');
    animate.mockClear();
    await press('Use username and password');

    expect(heightChanges(animate)).toEqual([
      ['200px', '44px'],
      ['44px', '200px'],
    ]);
  });

  async function signInWithCode() {
    await press('Type access code');
    fireEvent.change(screen.getByLabelText('Access code'), { target: { value: 'QX7' } });
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Sign in' }));
    });
    await settle();
  }

  function canScan() {
    return !screen.getByRole<HTMLButtonElement>('button', { name: 'Scan access card' }).disabled;
  }

  it('lets the player sign in again when the session is refused while the screen collapses', async () => {
    openApp('/networks/public/sign-in', {
      ...twoNetworks,
      sessionError: { status: 401, code: 'errors.characterSessionEnded' },
    });
    await screen.findByRole('button', { name: 'Scan access card' });
    stubAnimations();
    await signInWithCode();
    await screen.findByText('Your session has ended. Sign in again.');

    expect(canScan()).toBe(true);
  });

  it('lets the player sign in again after going back while the screen collapses', async () => {
    await openSelection();
    chooseAlpha();
    await screen.findByRole('button', { name: 'Scan access card' });
    stubAnimations();
    await signInWithCode();
    goInHistory(-1);
    await settle();

    expect(canScan()).toBe(true);
  });

  it('collapses the first page after sign-in into view only when it is shown', async () => {
    const { finishAll } = stubAnimations();
    await openSignIn();
    await press('Type access code');
    fireEvent.change(screen.getByLabelText('Access code'), { target: { value: 'QX7' } });
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Sign in' }));
    });
    await settle();
    finishAll();
    await settle();

    expect(focusedText()).toBe('Captain Kira');
  });
});
