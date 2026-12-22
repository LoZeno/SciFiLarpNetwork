import { act, cleanup, fireEvent, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { withoutAsking } from '../../src/signedIn/unsavedText';
import { FakeContacts, sampleContact } from '../../stories/fakeApi/fakeContacts';
import {
  chooseArea,
  goInHistory,
  holdBack,
  homePath,
  openContacts,
  openHome,
  openPane,
  press,
  pressEscape,
  pressOn,
  removeAnimations,
  replacePageWith,
  settle,
  silentServer,
  stubAnimations,
} from './openSignedIn';

const question = 'Save your changes before you leave?';

function typeName(value: string) {
  fireEvent.change(screen.getByLabelText('Name'), { target: { value } });
}

async function openForm(contacts = new FakeContacts([sampleContact()])) {
  await openContacts({ contacts });
  await editVex();
  return contacts;
}

function goHome() {
  openPane();
  chooseArea('Home');
}

async function editVex() {
  await press(/^Vex/);
  await press('Edit contact');
}

function signOut() {
  fireEvent.click(screen.getByRole('button', { name: 'Sign out' }));
}

/** Opens the form of a contact whose removal was carried out, but without an answer. */
async function editAfterLostRemoval() {
  await openContacts({
    contacts: new FakeContacts([sampleContact()]).interrupt('DELETE /:id', 'answerLost'),
  });
  await press(/^Vex/);
  await press('Remove contact');
  await press('Remove contact');
  await waitFor(() => expect(screen.getAllByRole('alert')).toHaveLength(2));
  await press('Cancel');
  await press('Edit contact');
}

async function openFormAfterHome() {
  await openHome();
  openPane();
  chooseArea('Contacts');
  await editVex();
}

async function openFormBeforeHome() {
  await openContacts();
  goHome();
  await screen.findByRole('heading', { name: 'Captain Kira' });
  goInHistory(-1);
  await editVex();
}

const waysOut: readonly (readonly [string, () => void])[] = [
  ['choosing an area', goHome],
  ['the About link', () => fireEvent.click(screen.getByRole('link', { name: 'About' }))],
  ['Sign out', () => fireEvent.click(screen.getByRole('button', { name: 'Sign out' }))],
  ['Escape', pressEscape],
  ['a click beside the panel', () => fireEvent.click(screen.getByRole('dialog'))],
];

function isAsked(): boolean {
  return screen.queryByRole('heading', { name: question }) !== null;
}

function questionLayer() {
  return screen.findByRole('dialog', { name: question });
}

function homeArea() {
  const pane = screen.getByRole('navigation', { name: 'Navigation' });
  return within(pane).getByRole('link', { name: 'Home' });
}

function closeTab(): boolean {
  const event = new Event('beforeunload', { cancelable: true });
  window.dispatchEvent(event);
  return event.defaultPrevented;
}

/** What older Chromium, before version 119, reads to show its warning. */
function returnValueOnClose(): unknown {
  const event = new Event('beforeunload', { cancelable: true });
  Object.defineProperty(event, 'returnValue', { value: undefined, writable: true });
  window.dispatchEvent(event);
  return (event as Event & { returnValue: unknown }).returnValue;
}

describe('Text that is not saved (SPEC-58)', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    removeAnimations();
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
    vi.useRealTimers();
  });

  it.each(waysOut)('asks before %s', async (_name, leave) => {
    await openForm();
    typeName('Vexis');
    leave();

    expect(isAsked()).toBe(true);
  });

  it.each(waysOut)('does not ask before %s when nothing was typed', async (_name, leave) => {
    await openForm();
    leave();

    expect(isAsked()).toBe(false);
  });

  it('asks in Italian', async () => {
    window.localStorage.setItem('scifi-larp-network.locale', 'it');
    await openContactsInItalian();
    fireEvent.change(screen.getByLabelText('Nome'), { target: { value: 'Vexis' } });
    pressEscape();

    expect(
      screen.getByRole('heading', { name: 'Vuoi salvare le modifiche prima di uscire?' }),
    ).toBeDefined();
  });

  it('does not ask when the text is back to what it was', async () => {
    await openForm();
    typeName('Vexis');
    typeName('Vex');
    pressEscape();

    expect(isAsked()).toBe(false);
  });

  it('does not ask on Cancel', async () => {
    await openForm();
    typeName('Vexis');
    await press('Cancel');
    await screen.findByRole('button', { name: 'Edit contact' });

    expect(isAsked()).toBe(false);
  });

  it('saves and then leaves', async () => {
    const contacts = await openForm();
    typeName('Vexis');
    goHome();
    fireEvent.click(await saveInQuestion());
    await screen.findByRole('heading', { name: 'Captain Kira' });

    expect(contacts.contacts.map(({ name }) => name)).toEqual(['Vexis']);
  });

  it("leaves without saving on Don't save", async () => {
    const contacts = await openForm();
    typeName('Vexis');
    goHome();
    await press("Don't save");
    await screen.findByRole('heading', { name: 'Captain Kira' });

    expect(contacts.contacts.map(({ name }) => name)).toEqual(['Vex']);
  });

  it.each([
    ['Stay', () => press('Stay')],
    ['Escape', () => Promise.resolve(pressEscape())],
  ])('keeps the player and the text on %s', async (_name, stay) => {
    await openForm();
    typeName('Vexis');
    goHome();
    await stay();

    expect([isAsked(), screen.getByLabelText<HTMLInputElement>('Name').value]).toEqual([
      false,
      'Vexis',
    ]);
  });

  it('keeps the text, and says why, when saving is refused', async () => {
    await openForm(
      new FakeContacts([sampleContact()]).interrupt('PUT /:id', {
        status: 400,
        code: 'errors.invalidName',
      }),
    );
    typeName('Vexis');
    goHome();
    fireEvent.click(await saveInQuestion());
    await screen.findByText('Enter a name of 1 to 64 characters.');

    expect(screen.getByLabelText<HTMLInputElement>('Name').value).toBe('Vexis');
  });

  it('signs out when Sign out was chosen last, while the question was open', async () => {
    await openForm();
    typeName('Vexis');
    goHome();
    await screen.findByRole('heading', { name: question });
    fireEvent.click(screen.getByRole('button', { name: 'Sign out' }));
    await press("Don't save");

    expect(await screen.findByText('You have signed out.')).toBeDefined();
  });

  it('signs out when Sign out was chosen while the text was being saved', async () => {
    await openForm();
    typeName('Vexis');
    goHome();
    fireEvent.click(await saveInQuestion());
    fireEvent.click(screen.getByRole('button', { name: 'Sign out' }));

    expect(await screen.findByText('You have signed out.')).toBeDefined();
  });

  it.each([
    ['Back', openFormAfterHome, -1],
    ['Forward', openFormBeforeHome, 1],
  ])("asks before the browser's %s", async (_name, open, steps) => {
    await open();
    typeName('Vexis');
    goInHistory(steps);

    expect(await screen.findByRole('heading', { name: question })).toBeDefined();
  });

  it("keeps the text when the player stays after the browser's Back", async () => {
    await openFormAfterHome();
    typeName('Vexis');
    goInHistory(-1);
    await press('Stay');

    expect(screen.getByLabelText<HTMLInputElement>('Name').value).toBe('Vexis');
  });

  it("goes back on Don't save after the browser's Back", async () => {
    await openFormAfterHome();
    typeName('Vexis');
    goInHistory(-1);
    await press("Don't save");

    expect(await screen.findByRole('heading', { name: 'Captain Kira' })).toBeDefined();
  });

  it('gives the form back when the server never answers the save', async () => {
    await openForm();
    typeName('Vexis');
    goHome();
    vi.stubGlobal('fetch', silentServer);
    vi.useFakeTimers({ shouldAdvanceTime: true });
    fireEvent.click(await saveInQuestion());
    await act(() => vi.advanceTimersByTimeAsync(15_000));
    await screen.findByText('The request could not be completed.');
    await settle();

    expect([isAsked(), screen.getByLabelText<HTMLInputElement>('Name').value]).toEqual([
      false,
      'Vexis',
    ]);
  });

  it("does not ask while the form's own Save is waiting for its answer", async () => {
    await openForm();
    typeName('Vexis');
    holdBack('PUT', '/contacts');
    await press('Save');
    goHome();

    expect(isAsked()).toBe(false);
  });

  it("goes on when the form's own Save gets its answer", async () => {
    await openForm();
    typeName('Vexis');
    const release = holdBack('PUT', '/contacts');
    await press('Save');
    goHome();
    release();

    expect(await screen.findByRole('heading', { name: 'Captain Kira' })).toBeDefined();
  });

  it("stays on the form without a question when the form's own Save is refused", async () => {
    await openForm(
      new FakeContacts([sampleContact()]).interrupt('PUT /:id', {
        status: 400,
        code: 'errors.invalidName',
      }),
    );
    typeName('Vexis');
    const release = holdBack('PUT', '/contacts');
    await press('Save');
    goHome();
    release();
    await screen.findByText('Enter a name of 1 to 64 characters.');
    await settle();

    expect([isAsked(), screen.getByLabelText<HTMLInputElement>('Name').value]).toEqual([
      false,
      'Vexis',
    ]);
  });

  it('stays on a tap beside the question after an area was tapped in the pane', async () => {
    await openForm();
    typeName('Vexis');
    openPane();
    pressOn(homeArea());
    pressOn(await questionLayer());

    expect(isAsked()).toBe(false);
  });

  it('stays on a tap beside the question after a press in the form', async () => {
    await openForm();
    typeName('Vexis');
    pressOn(screen.getByLabelText('Name'));
    pressEscape();
    pressOn(await questionLayer());

    expect(isAsked()).toBe(false);
  });

  it('keeps the question open when a press inside it ends beside it', async () => {
    await openForm();
    typeName('Vexis');
    pressOn(screen.getByRole('button', { name: 'Sign out' }));
    const layer = await questionLayer();
    fireEvent.pointerDown(screen.getByRole('heading', { name: question }));
    fireEvent.click(layer);

    expect(isAsked()).toBe(true);
  });

  it('keeps the text when the tap that closes the pane lands on Cancel', async () => {
    await openForm();
    typeName('Vexis');
    openPane();
    pressOn(screen.getByRole('button', { name: 'Cancel' }));
    await settle();

    expect(screen.getByLabelText<HTMLInputElement>('Name').value).toBe('Vexis');
  });

  it('forgets the discarded text when the player goes back while the page collapses', async () => {
    await openFormAfterHome();
    typeName('Vexis');
    stubAnimations();
    goHome();
    await press("Don't save");
    goInHistory(-1);
    await settle();

    expect(screen.queryByDisplayValue('Vexis')).toBeNull();
  });

  it('forgets the discarded text when the contact is opened again while it collapses', async () => {
    await openForm();
    typeName('Vexis');
    stubAnimations();
    pressEscape();
    await press("Don't save");
    await press(/^Vex/);
    await settle();

    expect(screen.queryByDisplayValue('Vexis')).toBeNull();
  });

  it('asks again after the player stayed', async () => {
    await openForm();
    typeName('Vexis');
    goHome();
    await press('Stay');
    goHome();

    expect(isAsked()).toBe(true);
  });

  it("asks before the browser's Back to a page the application had sent the player to", async () => {
    await openHome();
    replacePageWith(homePath, withoutAsking());
    openPane();
    chooseArea('Contacts');
    await editVex();
    typeName('Vexis');
    goInHistory(-1);

    expect(await screen.findByRole('heading', { name: question })).toBeDefined();
  });

  it('asks before a page change that takes the place of this page', async () => {
    await openForm();
    typeName('Vexis');
    replacePageWith(homePath);

    expect(isAsked()).toBe(true);
  });

  it.each([
    ['errors.characterSessionEnded', 401, 'Your session has ended. Sign in again.'],
    ['errors.deviceNotRegistered', 403, 'Register this device'],
  ])(
    'sends the player on after a save that finds %s, without saving again',
    async (code, status, text) => {
      const requests = await openContacts({
        contacts: new FakeContacts([sampleContact()]).interrupt('PUT /:id', { status, code }),
      });
      await editVex();
      typeName('Vexis');
      await press('Save');
      await screen.findByText(text);

      expect(requests.filter(({ method }) => method === 'PUT')).toHaveLength(1);
    },
  );

  it.each([
    ['Sign out', signOut, () => screen.findByText('You have signed out.')],
    ['an area', goHome, () => screen.findByRole('heading', { name: 'Captain Kira' })],
  ])('goes on to %s on Save when the contact turns out removed', async (_name, leave, arrival) => {
    await editAfterLostRemoval();
    typeName('Vexis');
    leave();
    fireEvent.click(await saveInQuestion());

    expect(await arrival()).toBeDefined();
  });

  it('lets an ended session go to sign-in without a question', async () => {
    await openForm();
    typeName('Vexis');
    await fetch('http://localhost/api/v1/device/character-session', { method: 'DELETE' });
    act(() => {
      document.dispatchEvent(new Event('visibilitychange'));
    });

    expect(await screen.findByText('Your session has ended. Sign in again.')).toBeDefined();
  });

  it("shows the browser's own warning when the tab closes", async () => {
    await openForm();
    typeName('Vexis');

    expect(closeTab()).toBe(true);
  });

  it('asks older browsers for their warning too when the tab closes', async () => {
    await openForm();
    typeName('Vexis');

    expect(returnValueOnClose()).toBe('');
  });

  it('lets the tab close when nothing was typed', async () => {
    await openForm();

    expect(closeTab()).toBe(false);
  });
});

async function openContactsInItalian() {
  const { openApp, contactsPagePath } = await import('./openSignedIn');
  openApp(contactsPagePath);
  await press(/^Vex/);
  await press('Modifica contatto');
}

/** The form behind the question has a Save button too, but out of reach. */
async function saveInQuestion() {
  await screen.findByRole('heading', { name: question });
  return screen.getByRole('button', { name: 'Save' });
}
