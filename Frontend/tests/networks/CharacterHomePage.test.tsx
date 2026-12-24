import { act, cleanup, fireEvent, render, screen, within } from '@testing-library/react';
import { Route, Routes } from 'react-router-dom';
import { DataMemoryRouter } from '../../stories/support/DataMemoryRouter';
import { QuietLiveUpdates } from '../signedIn/QuietLiveUpdates';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AppRouter } from '../../src/app/AppRouter';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import { CharacterHomePage } from '../../src/networks/CharacterHomePage';
import { SignedInFrame } from '../../src/signedIn/SignedInFrame';
import { useSignedInCharacter } from '../../src/signedIn/signedInCharacter';
import { contactsFeature, FakeContacts } from '../../stories/fakeApi/fakeContacts';
import {
  stubDeviceServer,
  type RecordedRequest,
  type TestNetwork,
  type TestServerOptions,
  type TestSession,
} from '../device/deviceTestServer';

const alphaGroup: TestNetwork = {
  networkId: 'n-alpha',
  code: 'alpha',
  name: 'Alpha Group',
  theme: 'red',
};
const publicNet: TestNetwork = {
  networkId: 'n-public',
  code: 'public',
  name: 'Public Net',
  theme: 'blue',
};
const signedIn = { title: 'Captain', name: 'Kira', networkCode: 'alpha' };

function renderAt(path: string) {
  return render(
    <LocaleProvider>
      <QuietLiveUpdates>
        <DataMemoryRouter initialEntries={[path]}>
          <AppRouter />
        </DataMemoryRouter>
      </QuietLiveUpdates>
    </LocaleProvider>,
  );
}

const contacts = { relation: 'urn:scifilarnetwork:rels:sample-contacts', title: 'Contacts' };
const lab = { relation: 'urn:scifilarnetwork:rels:sample-lab', title: 'Lab' };
const unknown = { relation: 'urn:scifilarnetwork:rels:sample-unknown', title: 'Unknown' };
const samplePages = [
  { relation: lab.relation, path: 'lab' },
  { relation: contacts.relation, path: 'contacts' },
];

/** Opens the home with pages for the Contacts and Lab samples, whatever features the client has. */
async function openHomeWithPages(session: Partial<TestSession>, code = 'alpha') {
  stubDeviceServer({
    registered: true,
    deviceNetworks: [{ ...alphaGroup, code }],
    session: { ...signedIn, networkCode: code, ...session },
  });
  render(
    <LocaleProvider>
      <QuietLiveUpdates>
        <DataMemoryRouter initialEntries={[`/networks/${encodeURIComponent(code)}/home`]}>
          <Routes>
            <Route element={<SignedInFrame featureRoutes={samplePages} />}>
              <Route
                path="/networks/:code/home"
                element={<CharacterHomePage featureRoutes={samplePages} />}
              />
            </Route>
          </Routes>
        </DataMemoryRouter>
      </QuietLiveUpdates>
    </LocaleProvider>,
  );
  await screen.findByRole('heading', { name: 'Captain Kira' });
}

function featureLinks() {
  const menu = screen.queryByRole('navigation', { name: 'Features' });
  return (menu === null ? [] : within(menu).getAllByRole('link')).map((link) => [
    link.textContent,
    link.getAttribute('href'),
  ]);
}

describe('Character home (WEBFORM-38)', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it("shows the signed-in character's title and name", async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [alphaGroup], session: signedIn });
    renderAt('/networks/alpha/home');

    expect(await screen.findByRole('heading', { name: 'Captain Kira' })).toBeDefined();
  });

  it('shows only the name of a character without a title', async () => {
    stubDeviceServer({
      registered: true,
      deviceNetworks: [alphaGroup],
      session: { ...signedIn, title: null },
    });
    renderAt('/networks/alpha/home');

    expect(await screen.findByRole('heading', { name: 'Kira' })).toBeDefined();
  });

  it("is shown in the network's look", async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [alphaGroup], session: signedIn });
    renderAt('/networks/alpha/home');

    expect(await screen.findByRole('heading', { name: 'Alpha Group' })).toBeDefined();
  });

  it.each([
    ['en', 'Inbox address: #kira@alpha'],
    ['it', 'Indirizzo della casella: #kira@alpha'],
  ])("shows the character's inbox address (%s)", async (locale, text) => {
    window.localStorage.setItem('scifi-larp-network.locale', locale);
    await openHomeWithPages({ inboxAddress: '#kira@alpha' });

    expect(screen.getByText('#kira@alpha').parentElement?.textContent).toBe(text);
  });

  it('shows no inbox address without an open inbox', async () => {
    await openHomeWithPages({});

    expect(screen.queryByText(/Inbox address/)).toBeNull();
  });

  it("lists the features the server offers, in the server's order", async () => {
    await openHomeWithPages({ features: [contacts, lab] });

    expect(featureLinks()).toEqual([
      ['Contacts', '/networks/alpha/contacts'],
      ['Lab', '/networks/alpha/lab'],
    ]);
  });

  it('does not list a feature the server does not offer', async () => {
    await openHomeWithPages({ features: [contacts] });

    expect(featureLinks()).toEqual([['Contacts', '/networks/alpha/contacts']]);
  });

  it('opens the contacts page from its tile', async () => {
    stubDeviceServer({
      registered: true,
      deviceNetworks: [alphaGroup],
      session: { ...signedIn, features: [contactsFeature] },
      contacts: new FakeContacts(),
    });
    renderAt('/networks/alpha/home');
    fireEvent.click(await screen.findByRole('link', { name: 'Contacts' }));

    expect(await screen.findByText('You have no contacts yet.')).toBeDefined();
  });

  it('leaves out a feature this client has no page for', async () => {
    await openHomeWithPages({ features: [unknown, lab] });

    expect(featureLinks()).toEqual([['Lab', '/networks/alpha/lab']]);
  });

  it('encodes the network code in the addresses', async () => {
    await openHomeWithPages({ features: [lab] }, 'a b');

    expect(featureLinks()).toEqual([['Lab', '/networks/a%20b/lab']]);
  });

  it.each([
    ['en', 'Features'],
    ['it', 'Funzioni'],
  ])('names the menu for screen readers (%s)', async (locale, name) => {
    window.localStorage.setItem('scifi-larp-network.locale', locale);
    await openHomeWithPages({ features: [lab] });

    expect(screen.getByRole('navigation', { name })).toBeDefined();
  });

  it.each([
    ['en', 'No features are available yet.'],
    ['it', 'Nessuna funzione è ancora disponibile.'],
  ])('says so when there are no features (%s)', async (locale, text) => {
    window.localStorage.setItem('scifi-larp-network.locale', locale);
    await openHomeWithPages({});

    expect(screen.getByText(text)).toBeDefined();
  });

  it('updates the features when the player comes back to the tab', async () => {
    await openHomeWithPages({ features: [contacts] });
    stubDeviceServer({
      registered: true,
      deviceNetworks: [alphaGroup],
      session: { ...signedIn, features: [contacts, lab] },
    });
    becomeVisible();

    expect(await screen.findByRole('link', { name: 'Lab' })).toBeDefined();
  });

  it('opens the home of the network the character is signed in to', async () => {
    stubDeviceServer({
      registered: true,
      deviceNetworks: [alphaGroup, publicNet],
      session: { ...signedIn, networkCode: 'public' },
    });
    renderAt('/networks/alpha/home');
    await screen.findByRole('heading', { name: 'Captain Kira' });

    expect(screen.getByRole('heading', { name: 'Public Net' })).toBeDefined();
  });

  it('offers no language choice after sign-in', async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [alphaGroup], session: signedIn });
    renderAt('/networks/alpha/home');
    await screen.findByRole('heading', { name: 'Captain Kira' });

    expect(screen.queryByRole('combobox', { name: 'Language' })).toBeNull();
  });

  it('offers no language choice when the networks could not be read', async () => {
    stubDeviceServer({
      registered: true,
      deviceError: { status: 503, code: 'errors.serviceUnavailable' },
    });
    renderAt('/networks/alpha/home');
    await screen.findByRole('button', { name: 'Retry' });

    expect(screen.queryByRole('combobox', { name: 'Language' })).toBeNull();
  });

  it('sends an unregistered device to the registration screen', async () => {
    stubDeviceServer({ registered: false });
    renderAt('/networks/alpha/home');

    expect(await screen.findByRole('heading', { name: 'Register this device' })).toBeDefined();
  });

  it('offers Retry when the session could not be read', async () => {
    stubDeviceServer({
      registered: true,
      deviceNetworks: [alphaGroup],
      sessionError: { status: 503, code: 'errors.serviceUnavailable' },
    });
    renderAt('/networks/alpha/home');

    expect(await screen.findByRole('button', { name: 'Retry' })).toBeDefined();
  });

  it('reads the session again on Retry', async () => {
    const requests = stubDeviceServer({
      registered: true,
      deviceNetworks: [alphaGroup],
      sessionError: { status: 503, code: 'errors.serviceUnavailable' },
    });
    renderAt('/networks/alpha/home');
    fireEvent.click(await screen.findByRole('button', { name: 'Retry' }));
    await screen.findByRole('button', { name: 'Retry' });

    expect(
      requests.filter((request) => request.path === '/api/v1/device/character-session'),
    ).toHaveLength(2);
  });
});

const sessionPath = '/api/v1/device/character-session';

async function openHome(options: TestServerOptions = {}) {
  const requests = stubDeviceServer({
    registered: true,
    deviceNetworks: [alphaGroup],
    session: signedIn,
    ...options,
  });
  renderAt('/networks/alpha/home');
  await screen.findByRole('heading', { name: 'Captain Kira' });
  return requests;
}

function signOut() {
  fireEvent.click(screen.getByRole('button', { name: 'Sign out' }));
}

describe('Signing out (WEBFORM-26)', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it('ends the session on the server before it opens the sign-in screen', async () => {
    const requests = await openHome();
    const before = requests.length;
    signOut();
    await screen.findByRole('button', { name: 'Scan access card' });

    expect(requests[before]).toMatchObject({ method: 'DELETE', path: sessionPath });
  });

  it("opens the same network's sign-in screen, which says so", async () => {
    await openHome();
    signOut();

    expect(await screen.findByText('You have signed out.')).toBeDefined();
  });

  it('says so in Italian', async () => {
    window.localStorage.setItem('scifi-larp-network.locale', 'it');
    await openHome();
    fireEvent.click(screen.getByRole('button', { name: 'Esci' }));

    expect(await screen.findByText('Hai effettuato la disconnessione.')).toBeDefined();
  });

  it('hides the character at once', async () => {
    await openHome();
    signOut();

    expect(screen.queryByRole('heading', { name: 'Captain Kira' })).toBeNull();
  });

  it('says the character is still signed in when it fails', async () => {
    await openHome({ endSessionError: { status: 503, code: 'errors.serviceUnavailable' } });
    signOut();

    expect(await screen.findByText('Sign-out failed. You are still signed in.')).toBeDefined();
  });

  it('keeps the character hidden when it fails', async () => {
    await openHome({ endSessionError: { status: 503, code: 'errors.serviceUnavailable' } });
    signOut();
    await screen.findByRole('button', { name: 'Retry' });

    expect(screen.queryByRole('heading', { name: 'Captain Kira' })).toBeNull();
  });

  it('signs out on Retry', async () => {
    await openHome({
      endSessionError: { status: 503, code: 'errors.serviceUnavailable' },
      endSessionFailures: 1,
    });
    signOut();
    fireEvent.click(await screen.findByRole('button', { name: 'Retry' }));

    expect(await screen.findByText('You have signed out.')).toBeDefined();
  });

  it('is not offered while the session could not be read', async () => {
    stubDeviceServer({
      registered: true,
      deviceNetworks: [alphaGroup],
      sessionError: { status: 503, code: 'errors.serviceUnavailable' },
    });
    renderAt('/networks/alpha/home');
    await screen.findByRole('button', { name: 'Retry' });

    expect(screen.queryByRole('button', { name: 'Sign out' })).toBeNull();
  });
});

/** Ends the session as another tab of the same browser would. */
async function signOutInAnotherTab() {
  await fetch(`http://localhost${sessionPath}`, { method: 'DELETE' });
}

function restoreFromMemory() {
  act(() => {
    window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: true }));
  });
}

function becomeVisible() {
  act(() => {
    document.dispatchEvent(new Event('visibilitychange'));
  });
}

/** Waits until the session was read `count` times and the page shows the last answer. */
/** A character without an inbox checks the session once more when the live connection opens (SPEC-61). */
const readsUntilConnected = 2;

async function settleSessionReads(requests: readonly RecordedRequest[], count: number) {
  await vi.waitFor(() =>
    expect(
      requests.filter((request) => request.method === 'GET' && request.path === sessionPath),
    ).toHaveLength(count),
  );
  await act(async () => {
    await new Promise((resolve) => setTimeout(resolve, 0));
  });
}

function TypingPage() {
  return (
    <>
      <h2>{useSignedInCharacter().name}</h2>
      <input type="text" aria-label="Notes" />
    </>
  );
}

/** Opens a signed-in page with a text box, and types in it. */
async function openTypingPage() {
  const requests = stubDeviceServer({
    registered: true,
    deviceNetworks: [alphaGroup],
    session: signedIn,
  });
  render(
    <LocaleProvider>
      <QuietLiveUpdates>
        <DataMemoryRouter initialEntries={['/networks/alpha/notes']}>
          <Routes>
            <Route element={<SignedInFrame />}>
              <Route path="/networks/:code/notes" element={<TypingPage />} />
            </Route>
          </Routes>
        </DataMemoryRouter>
      </QuietLiveUpdates>
    </LocaleProvider>,
  );
  fireEvent.change(await screen.findByRole('textbox'), { target: { value: 'half a message' } });
  return requests;
}

describe('Coming back to the character home (WEBFORM-26)', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it('hides a page restored from memory until the server answers', async () => {
    await openHome();
    restoreFromMemory();

    expect(screen.queryByRole('heading', { name: 'Captain Kira' })).toBeNull();
  });

  it('shows a restored page again while the session lasts', async () => {
    await openHome();
    restoreFromMemory();

    expect(await screen.findByRole('heading', { name: 'Captain Kira' })).toBeDefined();
  });

  it.each([
    ['is restored from memory', restoreFromMemory],
    ['becomes visible', becomeVisible],
  ])('goes to sign-in when the page %s after the session ended', async (_, comeBack) => {
    await openHome();
    await signOutInAnotherTab();
    comeBack();

    expect(await screen.findByText('Your session has ended. Sign in again.')).toBeDefined();
  });

  it.each([
    ['is restored from memory', restoreFromMemory],
    ['becomes visible', becomeVisible],
  ])('goes to sign-in when the page %s after its network was closed', async (_, comeBack) => {
    await openHome();
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet], session: signedIn });
    comeBack();

    expect(await screen.findByRole('heading', { name: 'Network not found' })).toBeDefined();
  });

  describe('after the character signed in to another network', () => {
    async function comeBackAfterMoving(comeBack: () => void) {
      await openHome();
      const requests = stubDeviceServer({
        registered: true,
        deviceNetworks: [alphaGroup, publicNet],
        session: { ...signedIn, networkCode: 'public' },
      });
      comeBack();
      await screen.findByRole('heading', { name: 'Public Net' });
      await screen.findByRole('heading', { name: 'Captain Kira' });
      return requests;
    }

    it.each([
      ['is restored from memory', restoreFromMemory],
      ['becomes visible', becomeVisible],
    ])("opens that network's home when the page %s", async (_, comeBack) => {
      await comeBackAfterMoving(comeBack);

      expect(screen.getByRole('button', { name: 'Sign out' })).toBeDefined();
    });

    it('does not end that session', async () => {
      const requests = await comeBackAfterMoving(becomeVisible);

      expect(requests.filter((request) => request.method === 'DELETE')).toEqual([]);
    });
  });

  describe('after another character signed in to the same network', () => {
    const otherSession = { ...signedIn, sessionId: 's-other', title: null, name: 'Rin' };

    function signInAnotherCharacter() {
      stubDeviceServer({
        registered: true,
        deviceNetworks: [alphaGroup],
        session: otherSession,
      });
    }

    it.each([
      ['is restored from memory', restoreFromMemory],
      ['becomes visible', becomeVisible],
    ])('forgets a failed sign-out when the page %s', async (_, comeBack) => {
      await openHome({ endSessionError: { status: 503, code: 'errors.serviceUnavailable' } });
      signOut();
      await screen.findByText('Sign-out failed. You are still signed in.');
      signInAnotherCharacter();
      comeBack();

      expect(await screen.findByRole('heading', { name: 'Rin' })).toBeDefined();
    });

    it('clears what the previous character typed', async () => {
      await openTypingPage();
      signInAnotherCharacter();
      becomeVisible();
      await screen.findByRole('heading', { name: 'Rin' });

      expect(screen.getByRole('textbox')).toHaveProperty('value', '');
    });
  });

  it.each([
    ['is restored from memory', restoreFromMemory],
    ['becomes visible', becomeVisible],
  ])('still says a sign-out failed when the page %s in the same session', async (_, comeBack) => {
    const requests = await openHome({
      endSessionError: { status: 503, code: 'errors.serviceUnavailable' },
    });
    await settleSessionReads(requests, readsUntilConnected);
    signOut();
    await screen.findByText('Sign-out failed. You are still signed in.');
    comeBack();
    await settleSessionReads(requests, readsUntilConnected + 1);

    expect(screen.getByText('Sign-out failed. You are still signed in.')).toBeDefined();
  });

  it('keeps typed text when a visible tab finds the same session', async () => {
    const requests = await openTypingPage();
    await settleSessionReads(requests, readsUntilConnected);
    becomeVisible();
    await settleSessionReads(requests, readsUntilConnected + 1);

    expect(screen.getByRole('textbox')).toHaveProperty('value', 'half a message');
  });

  it('keeps the content of a visible tab while it checks', async () => {
    await openHome();
    becomeVisible();

    expect(screen.getByRole('heading', { name: 'Captain Kira' })).toBeDefined();
  });

  it('keeps the content of a visible tab when the server cannot be reached', async () => {
    await openHome();
    const unreachable = vi.fn<typeof fetch>().mockRejectedValue(new TypeError('Failed to fetch'));
    vi.stubGlobal('fetch', unreachable);
    becomeVisible();
    await vi.waitFor(() => expect(unreachable).toHaveBeenCalled());
    await act(async () => {
      await Promise.resolve();
    });

    expect(screen.getByRole('heading', { name: 'Captain Kira' })).toBeDefined();
  });
});
