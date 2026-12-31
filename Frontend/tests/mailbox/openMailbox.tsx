import { act, fireEvent, render, screen } from '@testing-library/react';
import { useLocation, useNavigate, type Location, type NavigateFunction } from 'react-router-dom';
import { AppRouter } from '../../src/app/AppRouter';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import { LiveUpdatesContext } from '../../src/liveUpdates/liveUpdates';
import { FakeBreachAlerts } from '../../stories/fakeApi/fakeBreachAlerts';
import {
  contactsFeature,
  FakeContacts,
  type FakeContact,
} from '../../stories/fakeApi/fakeContacts';
import { FakeEncryption, type FakeEncryptionOptions } from '../../stories/fakeApi/fakeEncryption';
import { FakeLiveUpdates } from '../../stories/fakeApi/fakeLiveUpdates';
import { FakeMailbox, mailboxFeature, type FakeMessage } from '../../stories/fakeApi/fakeMailbox';
import {
  FakeStorage,
  storageFeature,
  type FakeStorageItem,
} from '../../stories/fakeApi/fakeStorage';
import { FakeNews } from '../../stories/fakeApi/fakeNews';
import type { SirenFeature } from '../../stories/fakeApi/sirenResources';
import { DataMemoryRouter } from '../../stories/support/DataMemoryRouter';
import {
  stubDeviceServer,
  type RecordedRequest,
  type TestSession,
} from '../device/deviceTestServer';

export const mailboxPagePath = '/networks/public/mailbox';

export const texts = {
  write: 'Write message',
  continueDraft: 'Continue your message',
  alreadySent: 'Your message was already sent. Send this one too?',
  noInbox: 'This character has no inbox on this network.',
  sessionEnded: 'Your session has ended. Sign in again.',
};

/** The server a test talks to, which the test can change while the page is open. */
export interface MailboxWorld {
  readonly mailbox: FakeMailbox;
  readonly contacts: FakeContacts;
  readonly storage: FakeStorage;
  readonly encryption: FakeEncryption;
  readonly news: FakeNews;
  readonly breachAlerts: FakeBreachAlerts;
  readonly live: FakeLiveUpdates;
  readonly requests: RecordedRequest[];
  /** The character session the device reads now; `null` once it has ended. */
  session: TestSession | null;
  sessionError: { readonly status: number; readonly code: string } | null;
  /** Where the app is now, as the browser's address bar would show it. */
  readonly location: () => Location;
  readonly navigate: (path: string) => void;
}

export interface WorldOptions {
  readonly messages?: readonly FakeMessage[];
  readonly contacts?: readonly FakeContact[];
  readonly files?: readonly FakeStorageItem[];
  /** The levels of the inbox and of the Storage themselves; not protected when absent. */
  readonly inboxLevel?: number;
  readonly storageLevel?: number;
  readonly news?: FakeNews;
  readonly breachAlerts?: FakeBreachAlerts;
  readonly encryption?: FakeEncryptionOptions;
  readonly features?: readonly SirenFeature[];
  readonly locale?: string;
  /** The address the app opens, such as a page of the mailbox with its query. */
  readonly path?: string;
}

let location: Location | null = null;
let navigate: NavigateFunction | null = null;

function RouterProbe() {
  location = useLocation();
  navigate = useNavigate();
  return null;
}

export function createWorld(options: WorldOptions = {}): MailboxWorld {
  const contacts = new FakeContacts(options.contacts);
  const encryption = new FakeEncryption(options.encryption);
  const storage = new FakeStorage(options.files, encryption, options.storageLevel);
  const news = options.news ?? new FakeNews();
  const breachAlerts = options.breachAlerts ?? new FakeBreachAlerts();
  const mailbox = new FakeMailbox(options.messages, {
    contacts,
    storage,
    encryption,
    protectionLevel: options.inboxLevel ?? 0,
  });
  const changing: Pick<MailboxWorld, 'session' | 'sessionError'> = {
    session: {
      title: 'Captain',
      name: 'Kira',
      networkCode: 'public',
      inboxAddress: '#kira@public',
      features: options.features ?? [mailboxFeature, contactsFeature, storageFeature],
    },
    sessionError: null,
  };
  const requests = stubDeviceServer({
    registered: true,
    deviceNetworks: [{ networkId: 'n-public', code: 'public', name: 'Public Net', theme: 'blue' }],
    /** The test server reads an ended session as a missing one. */
    get session() {
      return (changing.session ?? undefined) as TestSession;
    },
    get sessionError() {
      return changing.sessionError;
    },
    contacts,
    storage,
    encryption,
    mailbox,
    news,
    breachAlerts,
  });
  return Object.assign(changing, {
    mailbox,
    contacts,
    storage,
    encryption,
    news,
    breachAlerts,
    live: new FakeLiveUpdates(),
    requests,
    location: () => location!,
    navigate: (path: string) => act(() => void navigate!(path)),
  });
}

/** Opens the app as a browser would load it, with nothing kept from a page shown before. */
export function openApp(world: MailboxWorld, path = mailboxPagePath, locale = 'en') {
  window.localStorage.setItem('scifi-larp-network.locale', locale);
  return render(
    <LocaleProvider>
      <LiveUpdatesContext value={world.live}>
        <DataMemoryRouter initialEntries={[path]}>
          <AppRouter />
          <RouterProbe />
        </DataMemoryRouter>
      </LiveUpdatesContext>
    </LocaleProvider>,
  );
}

/** Opens the mailbox and waits until its list is shown. */
export async function openMailbox(options: WorldOptions = {}): Promise<MailboxWorld> {
  const world = createWorld(options);
  openApp(world, options.path ?? mailboxPagePath, options.locale ?? 'en');
  await screen.findByRole('heading', { name: options.locale === 'it' ? 'Messaggi' : 'Messages' });
  await screen.findByRole('button', {
    name: /^(Write message|Continue your message|Scrivi messaggio)$/,
  });
  return world;
}

export async function press(name: string | RegExp) {
  fireEvent.click(await screen.findByRole('button', { name }));
}

export async function follow(name: string | RegExp) {
  fireEvent.click(await screen.findByRole('link', { name }));
}

export function type(label: string | RegExp, value: string) {
  fireEvent.change(screen.getByLabelText(label, { selector: 'input, textarea' }), {
    target: { value },
  });
}

export async function valueOf(label: string | RegExp): Promise<string> {
  return (await screen.findByLabelText<HTMLInputElement>(label, { selector: 'input, textarea' }))
    .value;
}

/** Opens a new message and types a whole draft to one address. */
export async function writeDraft(
  draft: { readonly to?: string; readonly title?: string; readonly body?: string } = {},
) {
  await press(texts.write);
  await screen.findByRole('heading', { name: 'New message' });
  type('Address 1', draft.to ?? '#zed@public');
  type('Title', draft.title ?? 'Status');
  type('Text', draft.body ?? 'All quiet.');
}

/** The bodies of the sends the server received. */
export function sends(world: MailboxWorld): readonly Record<string, unknown>[] {
  return world.requests
    .filter(
      (request) => request.method === 'POST' && request.path === '/api/v1/device/mailbox/sent',
    )
    .map((request) => request.body as Record<string, unknown>);
}

export function sentTitles(world: MailboxWorld): readonly string[] {
  return world.mailbox.messages.filter(({ view }) => view === 'sent').map(({ title }) => title);
}

export function requestsTo(world: MailboxWorld, method: string, path: RegExp) {
  return world.requests.filter((request) => request.method === method && path.test(request.path));
}

/** Opens a message of the list by its title. */
export async function openMessage(title: string) {
  await follow(new RegExp(title));
  await screen.findByRole('heading', { name: title });
}

/** Lets answered requests, live connections and ended animations take effect. */
export async function settle(ms = 30) {
  await act(async () => {
    await new Promise((resolve) => setTimeout(resolve, ms));
  });
}
