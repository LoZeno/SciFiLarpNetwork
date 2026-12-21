import { act, cleanup, fireEvent, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { contactsFeature } from '../../stories/fakeApi/fakeContacts';
import {
  chooseArea,
  focusedText,
  isPaneOpen,
  navigationButton,
  openContacts,
  openHome,
  openPane,
  pressEscape,
  pressOn,
} from '../signedIn/openSignedIn';

function pane() {
  return screen.getByRole('navigation', { name: 'Navigation' });
}

function areas() {
  return [...pane().querySelectorAll('a')].map((link) => [
    link.textContent,
    link.getAttribute('href'),
  ]);
}

function pass(milliseconds: number) {
  act(() => {
    vi.advanceTimersByTime(milliseconds);
  });
}

function point(pointerType = 'mouse') {
  fireEvent.pointerEnter(pane(), { pointerType });
}

function leave() {
  fireEvent.pointerLeave(pane(), { pointerType: 'mouse' });
}

describe('Navigation pane (SPEC-58)', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    vi.useRealTimers();
    cleanup();
    vi.unstubAllGlobals();
  });

  it('lists Home and then the features the server offers', async () => {
    await openHome();

    expect(areas()).toEqual([
      ['Home', '/networks/public/home'],
      ['Contacts', '/networks/public/contacts'],
    ]);
  });

  it('leaves out a feature the server does not offer', async () => {
    await openHome({ session: { title: 'Captain', name: 'Kira', networkCode: 'public' } });

    expect(areas()).toEqual([['Home', '/networks/public/home']]);
  });

  it('marks the current page', async () => {
    await openContacts();

    expect(pane().querySelector('[aria-current="page"]')?.textContent).toBe('Contacts');
  });

  it('is named in Italian', async () => {
    window.localStorage.setItem('scifi-larp-network.locale', 'it');
    await openHome();

    expect(screen.getByRole('button', { name: 'Navigazione' })).toBeDefined();
  });

  it('is closed at first', async () => {
    await openHome();

    expect(isPaneOpen()).toBe(false);
  });

  it('keeps its areas out of reach while it is closed', async () => {
    await openHome();

    expect(pane().querySelector('.navigation-roll')?.hasAttribute('inert')).toBe(true);
  });

  describe('with a mouse', () => {
    beforeEach(async () => {
      await openHome();
      vi.useFakeTimers();
    });

    it('opens after pointing for a moment', () => {
      point();
      pass(100);

      expect(isPaneOpen()).toBe(true);
    });

    it('stays closed when the mouse only passes over it', () => {
      point();
      pass(50);
      leave();
      pass(500);

      expect(isPaneOpen()).toBe(false);
    });

    it('closes a moment after the mouse has left', () => {
      point();
      pass(100);
      leave();
      pass(300);

      expect(isPaneOpen()).toBe(false);
    });

    it('stays open when the mouse comes back in time', () => {
      point();
      pass(100);
      leave();
      pass(200);
      point();
      pass(500);

      expect(isPaneOpen()).toBe(true);
    });

    it('stays open when the button is pressed as well', () => {
      point();
      pass(100);
      fireEvent.pointerDown(navigationButton(), { pointerType: 'mouse' });
      fireEvent.click(navigationButton(), { detail: 1 });

      expect(isPaneOpen()).toBe(true);
    });
  });

  describe('by touch', () => {
    function tap() {
      point('touch');
      fireEvent.pointerDown(navigationButton(), { pointerType: 'touch' });
      fireEvent.click(navigationButton(), { detail: 1 });
    }

    it('opens on a tap', async () => {
      await openHome();
      tap();

      expect(isPaneOpen()).toBe(true);
    });

    it('closes on a second tap', async () => {
      await openHome();
      tap();
      tap();

      expect(isPaneOpen()).toBe(false);
    });

    it('closes on a tap outside', async () => {
      await openHome();
      tap();
      fireEvent.pointerDown(screen.getByRole('main'), { pointerType: 'touch' });

      expect(isPaneOpen()).toBe(false);
    });

    it('opens nothing under the tap that closes it', async () => {
      await openContacts();
      tap();
      pressOn(screen.getByRole('button', { name: /^Vex/ }));

      expect(screen.queryByRole('dialog')).toBeNull();
    });

    it('puts no focus on what is under the tap that closes it', async () => {
      await openContacts();
      tap();
      const search = screen.getByLabelText('Search contacts');
      pressOn(search);

      expect(document.activeElement).not.toBe(search);
    });

    it('leaves the next tap alone', async () => {
      await openContacts();
      tap();
      pressOn(screen.getByRole('main'));
      pressOn(screen.getByRole('button', { name: /^Vex/ }));

      expect(await screen.findByRole('dialog')).toBeDefined();
    });

    it('keeps the bar working while the pane is open', async () => {
      await openHome();
      tap();
      pressOn(screen.getByRole('button', { name: 'Sign out' }));

      expect(await screen.findByText('You have signed out.')).toBeDefined();
    });

    it('opens the area that is tapped', async () => {
      await openHome();
      tap();
      pressOn([...pane().querySelectorAll('a')].find((link) => link.textContent === 'Contacts')!);

      expect(await screen.findByRole('button', { name: 'Add contact' })).toBeDefined();
    });
  });

  it('lets a mouse press what it points at while the pane is still closing', async () => {
    await openContacts();
    openPane();
    pressOn(screen.getByRole('button', { name: /^Vex/ }), 'mouse');

    expect(await screen.findByRole('dialog')).toBeDefined();
  });

  describe('by keyboard', () => {
    it('opens with the button', async () => {
      await openHome();
      openPane();

      expect(isPaneOpen()).toBe(true);
    });

    it('closes on Escape', async () => {
      await openHome();
      openPane();
      pressEscape();

      expect(isPaneOpen()).toBe(false);
    });

    it('gives the focus back to the button on Escape', async () => {
      await openHome();
      openPane();
      pane().querySelector('a')?.focus();
      pressEscape();

      expect(document.activeElement).toBe(navigationButton());
    });

    it('closes when the focus moves out of it', async () => {
      await openHome();
      openPane();
      navigationButton().focus();
      act(() => screen.getByRole('button', { name: 'Sign out' }).focus());

      expect(isPaneOpen()).toBe(false);
    });
  });

  it('opens the chosen area', async () => {
    await openHome();
    openPane();
    chooseArea('Contacts');

    expect(await screen.findByRole('button', { name: 'Add contact' })).toBeDefined();
  });

  it('closes when an area is chosen', async () => {
    await openHome();
    openPane();
    chooseArea('Contacts');

    expect(isPaneOpen()).toBe(false);
  });

  it('only closes when the current page is chosen', async () => {
    const requests = await openContacts();
    const before = requests.length;
    openPane();
    chooseArea('Contacts');

    expect([isPaneOpen(), requests.length]).toEqual([false, before]);
  });

  it('follows a change of the features at the next page change', async () => {
    const session = { title: 'Captain', name: 'Kira', networkCode: 'public' };
    const features = [contactsFeature];
    await openHome({ session: { ...session, features } });
    features.pop();
    openPane();
    chooseArea('Contacts');

    await waitFor(() => expect(areas()).toEqual([['Home', '/networks/public/home']]));
  });

  it('leads the focus to the heading of the new page', async () => {
    await openHome();
    openPane();
    chooseArea('Contacts');
    await screen.findByRole('button', { name: 'Add contact' });

    expect(focusedText()).toBe('Contacts');
  });
});
