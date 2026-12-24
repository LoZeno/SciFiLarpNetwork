import { act, cleanup, fireEvent, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { FakeContacts, sampleContact } from '../../stories/fakeApi/fakeContacts';
import { stubDeviceServer } from '../device/deviceTestServer';
import {
  chooseArea,
  focusedText,
  holdBack,
  isPaneOpen,
  navigationButton,
  openApp,
  openContacts,
  openHome,
  openPane,
  press,
  pressEscape,
  removeAnimations,
  settle,
  signedInServer,
  stubAnimations,
} from './openSignedIn';

beforeEach(() => {
  window.localStorage.clear();
});

afterEach(() => {
  cleanup();
  removeAnimations();
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

function region() {
  return document.querySelector('.page-region')!;
}

function goTo(area: string) {
  openPane();
  chooseArea(area);
}

describe('Frame of the signed-in pages (SPEC-58)', () => {
  it('keeps the bar while the page changes', async () => {
    await openHome();
    const bar = screen.getByRole('banner');
    goTo('Contacts');
    await screen.findByRole('button', { name: 'Add contact' });

    expect(screen.getByRole('banner')).toBe(bar);
  });

  it('reads the session again on a page change', async () => {
    const requests = await openHome();
    const sessionReads = () =>
      requests.filter(({ path }) => path === '/api/v1/device/character-session').length;
    await settle();
    const before = sessionReads();
    goTo('Contacts');

    await waitFor(() => expect(sessionReads()).toBe(before + 1));
  });

  it('goes to sign-in when the session turns out to have ended', async () => {
    await openHome();
    await fetch('http://localhost/api/v1/device/character-session', { method: 'DELETE' });
    goTo('Contacts');

    expect(await screen.findByText('Your session has ended. Sign in again.')).toBeDefined();
  });

  it("shows the device's time", async () => {
    vi.useFakeTimers({ now: new Date(2026, 11, 21, 9, 5), toFake: ['Date'] });
    await openHome();

    expect(screen.getByRole('banner').querySelector('time')?.textContent).toBe('09:05');
  });

  it('has no pane before sign-in', async () => {
    openApp('/networks', {
      deviceNetworks: [
        { networkId: 'n-a', code: 'a', name: 'Net A', theme: 'blue' },
        { networkId: 'n-b', code: 'b', name: 'Net B', theme: 'red' },
      ],
    });
    await screen.findByText('Net A');

    expect(screen.queryByRole('button', { name: 'Navigation' })).toBeNull();
  });
});

describe('Page changes (SPEC-58)', () => {
  it('shows the old page until it has collapsed', async () => {
    const { finishAll } = stubAnimations();
    await openHome();
    finishAll();
    goTo('Contacts');
    await settle();

    expect(document.querySelector('.crt:not([hidden])')?.textContent).toContain('Captain Kira');
  });

  it('shows the new page once the old one has collapsed', async () => {
    const { finishAll } = stubAnimations();
    await openHome();
    finishAll();
    goTo('Contacts');
    finishAll();

    expect(await screen.findByRole('button', { name: 'Add contact' })).toBeDefined();
  });

  it('takes no clicks on a collapsing page', async () => {
    stubAnimations();
    await openHome();
    goTo('Contacts');

    expect(region().querySelector('.crt')?.hasAttribute('inert')).toBe(true);
  });

  it('loads the new page while the old one collapses', async () => {
    stubAnimations();
    const requests = await openHome();
    goTo('Contacts');

    await waitFor(() =>
      expect(requests.map(({ path }) => path)).toContain('/api/v1/device/contacts'),
    );
  });

  it('ends on the last page chosen', async () => {
    const { finishAll } = stubAnimations();
    await openHome();
    finishAll();
    goTo('Contacts');
    goTo('Home');
    finishAll();
    await settle();

    expect(region().textContent).not.toContain('Add contact');
  });

  it('changes at once with reduced motion', async () => {
    const { animate } = stubAnimations({ reducedMotion: true });
    await openHome();
    goTo('Contacts');
    await screen.findByRole('button', { name: 'Add contact' });

    expect(animate).not.toHaveBeenCalled();
  });

  it('shows the loading line until a slow page is ready', async () => {
    await openHome();
    goTo('Contacts');

    expect(within(screen.getByRole('main')).getByRole('status').textContent).toBe('Loading…');
  });

  it('leaves the pane open when it was opened again while a slow page loads', async () => {
    await openHome();
    const release = holdBack('GET', '/contacts');
    openPane();
    chooseArea('Contacts');
    navigationButton().focus();
    openPane();
    release();
    await screen.findByRole('button', { name: 'Add contact' });

    expect(isPaneOpen()).toBe(true);
  });

  it('shows a page that failed to load', async () => {
    await openHome({
      contacts: new FakeContacts().interrupt('GET', { status: 500, code: 'errors.requestFailed' }),
    });
    goTo('Contacts');

    expect(await screen.findByRole('button', { name: 'Retry' })).toBeDefined();
  });

  it('hides the page at once on sign-out, although animations can play', async () => {
    stubAnimations();
    await openHome();
    fireEvent.click(screen.getByRole('button', { name: 'Sign out' }));

    expect(document.body.textContent).not.toContain('Captain Kira');
  });
});

describe('Panels in front (SPEC-58)', () => {
  async function openVex() {
    await openContacts();
    const row = screen.getByRole('button', { name: /^Vex/ });
    row.focus();
    fireEvent.click(row);
    await screen.findByRole('heading', { name: 'Vex' });
  }

  function dimmedParts() {
    return [...document.querySelectorAll('.dimmed')].map((part) => part.className.split(' ')[0]);
  }

  it('keeps the list behind the contact, out of reach', async () => {
    await openVex();

    expect([region().textContent?.includes('Add contact'), region().hasAttribute('inert')]).toEqual(
      [true, true],
    );
  });

  it('dims what is behind the contact and nothing else', async () => {
    await openVex();

    expect([document.querySelectorAll('.dim-sheet-on').length, dimmedParts()]).toEqual([1, []]);
  });

  it('dims the contact and the bar under the open pane, but the list only once', async () => {
    await openVex();
    openPane();

    expect([document.querySelectorAll('.dim-sheet-on').length, dimmedParts()]).toEqual([
      1,
      ['network-bar', 'front-layer'],
    ]);
  });

  it('dims the contact behind the removal question', async () => {
    await openVex();
    await press('Remove contact');

    expect(dimmedParts()).toEqual(['front-layer']);
  });

  it('moves the focus into the contact', async () => {
    await openVex();

    expect(focusedText()).toBe('Vex');
  });

  it('gives the focus back to the row when the contact closes', async () => {
    await openVex();
    await press('Close');

    expect(focusedText()).toContain('#vex@public');
  });

  it('closes the pane first on Escape', async () => {
    await openVex();
    openPane();
    pressEscape();

    expect([isPaneOpen(), screen.queryByRole('dialog') !== null]).toEqual([false, true]);
  });

  it('closes the contact on Escape', async () => {
    await openVex();
    pressEscape();

    expect(screen.queryByRole('dialog')).toBeNull();
  });

  it('closes only the question on Escape', async () => {
    await openVex();
    await press('Remove contact');
    pressEscape();

    expect(screen.getAllByRole('dialog')).toHaveLength(1);
  });

  it('closes the contact on a click beside it', async () => {
    await openVex();
    fireEvent.click(screen.getByRole('dialog'));

    expect(screen.queryByRole('dialog')).toBeNull();
  });

  it('closes only the question on a click beside it', async () => {
    await openVex();
    await press('Remove contact');
    fireEvent.click(screen.getByRole('dialog', { name: /^Remove this contact/ }));

    expect(screen.getAllByRole('dialog')).toHaveLength(1);
  });

  it('stays open on a click inside it', async () => {
    await openVex();
    fireEvent.click(screen.getByRole('heading', { name: 'Vex' }));

    expect(screen.queryByRole('dialog')).not.toBeNull();
  });

  it('stays open when a press inside it ends beside it', async () => {
    await openVex();
    fireEvent.pointerDown(screen.getByRole('heading', { name: 'Vex' }));
    fireEvent.click(screen.getByRole('dialog'));

    expect(screen.queryByRole('dialog')).not.toBeNull();
  });

  it.each([
    ['the dark sheet', () => document.querySelector('.dim-sheet')!],
    ['the room beside the contact', () => screen.getByRole('dialog')],
  ])('closes only the open pane on a tap on %s', async (_name, tapped) => {
    await openVex();
    openPane();
    fireEvent.pointerDown(tapped());
    fireEvent.click(tapped());

    expect([isPaneOpen(), screen.queryByRole('dialog') !== null]).toEqual([false, true]);
  });

  it('closes on the next tap beside it once the pane is closed', async () => {
    await openVex();
    openPane();
    fireEvent.pointerDown(screen.getByRole('dialog'));
    fireEvent.click(screen.getByRole('dialog'));
    fireEvent.pointerDown(screen.getByRole('dialog'));
    fireEvent.click(screen.getByRole('dialog'));

    expect(screen.queryByRole('dialog')).toBeNull();
  });

  it('grows the details into the form from their own height', async () => {
    const { animate } = stubAnimations({ reducedMotion: false });
    vi.spyOn(HTMLElement.prototype, 'offsetHeight', 'get').mockImplementation(function (
      this: HTMLElement,
    ) {
      return this.querySelector('form') === null ? 200 : 500;
    });
    await openVex();
    await press('Edit contact');
    vi.restoreAllMocks();

    expect(animate).toHaveBeenCalledWith(
      [
        { height: '200px', overflow: 'hidden' },
        { height: '500px', overflow: 'hidden' },
      ],
      expect.anything(),
    );
  });

  it('shows a contact changed in front in the list as well', async () => {
    await openVex();
    await press('Edit contact');
    fireEvent.change(screen.getByLabelText('Name'), { target: { value: 'Vexis' } });
    await press('Save');

    await waitFor(() => expect(region().textContent).toContain('Vexis'));
  });
});

describe('About while a character is signed in (SPEC-58)', () => {
  const twoNetworks = {
    deviceNetworks: [
      { networkId: 'n-public', code: 'public', name: 'Public Net', theme: 'blue' },
      { networkId: 'n-alpha', code: 'alpha', name: 'Alpha Group', theme: 'red' },
    ],
  };

  async function openAboutFromHome() {
    await openHome();
    fireEvent.click(screen.getByRole('link', { name: 'About' }));
    await screen.findByText('Server version');
  }

  it('opens after a sign-out that failed', async () => {
    await openHome({ endSessionError: { status: 503, code: 'errors.serviceUnavailable' } });
    await press('Sign out');
    await screen.findByText('Sign-out failed. You are still signed in.');
    fireEvent.click(screen.getByRole('link', { name: 'About' }));

    expect(await screen.findByRole('heading', { name: 'About' })).toBeDefined();
  });

  it('says so when a sign-out started on it fails', async () => {
    await openHome({ endSessionError: { status: 503, code: 'errors.serviceUnavailable' } });
    fireEvent.click(screen.getByRole('link', { name: 'About' }));
    await screen.findByText('Server version');
    await press('Sign out');

    expect(await screen.findByText('Sign-out failed. You are still signed in.')).toBeDefined();
  });

  it('has the pane when it was opened from a page', async () => {
    await openHome();
    fireEvent.click(screen.getByRole('link', { name: 'About' }));
    await screen.findByText('Server version');

    expect(screen.getByRole('button', { name: 'Navigation' })).toBeDefined();
  });

  it.each([
    ['opened directly', () => openApp('/about')],
    [
      'opened from network selection',
      async () => {
        openApp('/networks', twoNetworks);
        await screen.findByRole('heading', { name: 'Choose a network' });
        fireEvent.click(screen.getByRole('link', { name: 'About' }));
      },
    ],
  ])('shows nothing of a signed-in character when %s', async (_way, open) => {
    await open();
    await screen.findByText('Server version');
    await settle();

    expect(
      ['Navigation', 'Sign out'].filter((name) => screen.queryByRole('button', { name }) !== null),
    ).toEqual([]);
  });

  it('asks nothing about the character session when opened directly', async () => {
    const requests = openApp('/about');
    await screen.findByText('Server version');
    await settle();

    expect(requests.map(({ path }) => path)).not.toContain('/api/v1/device/character-session');
  });

  it('goes back to network selection when it was opened directly', async () => {
    openApp('/about', twoNetworks);
    await screen.findByText('Server version');
    await press('Back');

    expect(await screen.findByRole('heading', { name: 'Choose a network' })).toBeDefined();
  });

  it('does not link to itself', async () => {
    await openAboutFromHome();

    expect(screen.queryByRole('link', { name: 'About' })).toBeNull();
  });

  it('has no pane without a signed-in character', async () => {
    openApp('/about', { session: undefined } as never);
    await screen.findByText('Server version');
    await settle();

    expect(screen.queryByRole('button', { name: 'Navigation' })).toBeNull();
  });

  it('stays open, without the pane, when the session has ended meanwhile', async () => {
    await openAboutFromHome();
    await fetch('http://localhost/api/v1/device/character-session', { method: 'DELETE' });
    act(() => {
      document.dispatchEvent(new Event('visibilitychange'));
    });
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Navigation' })).toBeNull());

    expect(screen.getByRole('heading', { name: 'About' })).toBeDefined();
  });

  it('follows a character who signed in to another network', async () => {
    await openAboutFromHome();
    stubDeviceServer(
      signedInServer({
        deviceNetworks: [
          { networkId: 'n-public', code: 'public', name: 'Public Net', theme: 'blue' },
          { networkId: 'n-alpha', code: 'alpha', name: 'Alpha Group', theme: 'red' },
        ],
        session: { title: null, name: 'Rin', networkCode: 'alpha' },
        contacts: new FakeContacts([sampleContact()]),
      }),
    );
    act(() => {
      document.dispatchEvent(new Event('visibilitychange'));
    });

    expect(await screen.findByRole('heading', { name: 'Alpha Group' })).toBeDefined();
  });
});
