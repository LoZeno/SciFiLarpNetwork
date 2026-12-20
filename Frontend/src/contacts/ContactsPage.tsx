import { useEffect, useMemo, useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import type { ApiClient } from '../api/client';
import { ClientRequests } from '../api/clientRequests';
import { contactsRelation, type SirenAction } from '../api/siren';
import { deviceNotRegisteredCode, deviceRegistrationPath } from '../device/deviceApi';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import {
  characterHomePath,
  characterSessionEndedCode,
  type SignedInCharacter,
  type SignInLocationState,
} from '../networks/characterSession';
import { networkSignInPath } from '../networks/deviceNetworks';
import { LoadFailure, LoadingPanel } from '../networks/PlayerShell';
import { SignedInPage } from '../networks/SignedInPage';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { alreadyRemoved, type ContactTarget } from './contactCommands';
import { ContactForm } from './ContactForm';
import { ContactListPanel } from './ContactListPanel';
import { ContactView } from './ContactView';
import {
  closeContactRequest,
  loadContacts,
  noInboxCode,
  previewNotes,
  type ContactList,
} from './contacts';

/** The signed-in character's contacts in the network of the address (WEBFORM-34). */
export function ContactsPage() {
  return <SignedInPage>{(character) => <Contacts character={character} />}</SignedInPage>;
}

function Contacts({ character }: { readonly character: SignedInCharacter }) {
  const { t } = useLocale();
  const href = character.links.find((link) => link.rel.includes(contactsRelation))?.href;
  const opened = useRef(href);
  opened.current ??= href;
  return opened.current === undefined ? (
    <StatusMessage kind="error">
      <p>{t(noInboxCode)}</p>
      <HomeLink networkCode={character.networkCode} />
    </StatusMessage>
  ) : (
    <OpenContacts href={opened.current} networkCode={character.networkCode} />
  );
}

function HomeLink({ networkCode }: { readonly networkCode: string }) {
  const { t } = useLocale();
  return (
    <Link className="hud-link" to={characterHomePath(networkCode)}>
      {t('common.back')}
    </Link>
  );
}

type Screen =
  | { readonly show: 'list'; readonly removed: boolean }
  | { readonly show: 'contact'; readonly href: string }
  | { readonly show: 'new'; readonly target: ContactTarget };

/** Sends the player on when a request says that the session or the device is no longer known. */
function useLostAccess(networkCode: string): (code: string) => boolean {
  const navigate = useNavigate();
  return (code) => {
    if (code === characterSessionEndedCode) {
      const state: SignInLocationState = { arrival: 'sessionEnded' };
      navigate(networkSignInPath(networkCode), { replace: true, state });
      return true;
    }
    if (code === deviceNotRegisteredCode) {
      navigate(deviceRegistrationPath, { replace: true });
      return true;
    }
    return false;
  };
}

type ListLoad =
  | { readonly state: 'loading' }
  | { readonly state: 'loaded'; readonly list: ContactList }
  | { readonly state: 'failed'; readonly code: string };

function useContactList(client: ApiClient, href: string, attempt: number): ListLoad {
  const [load, setLoad] = useState<ListLoad>({ state: 'loading' });
  useEffect(() => {
    let active = true;
    const settle = (next: ListLoad) => {
      if (active) {
        setLoad(next);
      }
    };
    setLoad({ state: 'loading' });
    loadContacts(client, href).then(
      (list) => settle({ state: 'loaded', list }),
      (error: unknown) => settle({ state: 'failed', code: errorCodeOf(error) }),
    );
    return () => {
      active = false;
    };
  }, [attempt, client, href]);
  return load;
}

/** The close action of the last list read, kept so that a lost answer can be settled while the list loads again. */
function useContactRequests(client: ApiClient, load: ListLoad): ClientRequests {
  const close = useRef<SirenAction | null>(null);
  if (load.state === 'loaded') {
    close.current = load.list.close;
  }
  return useMemo(
    () =>
      new ClientRequests(
        (action, values) => client.submitAction(action, values),
        (kind, requestId) => closeContactRequest(client, close.current!, kind, requestId),
      ),
    [client],
  );
}

function OpenContacts({
  href,
  networkCode,
}: {
  readonly href: string;
  readonly networkCode: string;
}) {
  const client = useDeviceApiClient();
  const isLostAccess = useLostAccess(networkCode);
  const [screen, setScreen] = useState<Screen>({ show: 'list', removed: false });
  const [attempt, setAttempt] = useState(0);
  const [search, setSearch] = useState('');
  const load = useContactList(client, href, attempt);
  const requests = useContactRequests(client, load);
  const drafts = useRef(0);
  const failedCode = load.state === 'failed' ? load.code : null;
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;

  useEffect(() => {
    if (failedCode !== null) {
      isLostAccessRef.current(failedCode);
    }
  }, [failedCode]);

  function backToList(removed = false) {
    setScreen({ show: 'list', removed });
    setAttempt((count) => count + 1);
  }

  if (load.state === 'failed') {
    return (
      <LoadFailure code={load.code} onRetry={() => setAttempt((count) => count + 1)}>
        <HomeLink networkCode={networkCode} />
      </LoadFailure>
    );
  }

  if (load.state === 'loading') {
    return <LoadingPanel />;
  }

  const { list } = load;
  const requestPreview = (text: string) => previewNotes(client, list.preview, text);
  switch (screen.show) {
    case 'new':
      return (
        <ContactForm
          key={screen.target.subject}
          target={screen.target}
          requests={requests}
          requestPreview={requestPreview}
          isLostAccess={isLostAccess}
          onSaved={(saved) =>
            saved === alreadyRemoved
              ? backToList(true)
              : setScreen({ show: 'contact', href: saved.href })
          }
          onCancel={() => backToList()}
        />
      );
    case 'contact':
      return (
        <ContactView
          key={screen.href}
          href={screen.href}
          requests={requests}
          requestPreview={requestPreview}
          isLostAccess={isLostAccess}
          onRemoved={() => backToList(true)}
          onBack={() => backToList()}
        />
      );
    case 'list':
      return (
        <ContactListPanel
          contacts={list.contacts}
          search={search}
          removed={screen.removed}
          homeLink={<HomeLink networkCode={networkCode} />}
          onSearch={setSearch}
          onOpen={(contact) => setScreen({ show: 'contact', href: contact.href })}
          onAdd={() => {
            drafts.current += 1;
            setScreen({
              show: 'new',
              target: { state: 'new', subject: `draft-${drafts.current}`, add: list.add },
            });
          }}
        />
      );
  }
}
