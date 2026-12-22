import { useEffect, useMemo, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import type { ApiClient } from '../api/client';
import { ClientRequests } from '../api/clientRequests';
import { contactsRelation, type SirenAction } from '../api/siren';
import { useLoad, type Load } from '../api/useLoad';
import { deviceNotRegisteredCode, deviceRegistrationPath } from '../device/deviceApi';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine } from '../hud/Crt';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { characterSessionEndedCode, type SignInLocationState } from '../networks/characterSession';
import { networkSignInPath } from '../networks/deviceNetworks';
import { LoadFailure } from '../networks/PlayerShell';
import { FrontLayer } from '../signedIn/FrontLayer';
import { useSignedInCharacter } from '../signedIn/signedInCharacter';
import { useLeave, withoutAsking } from '../signedIn/unsavedText';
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
  const { t } = useLocale();
  const character = useSignedInCharacter();
  const href = character.links.find((link) => link.rel.includes(contactsRelation))?.href;
  const opened = useRef(href);
  opened.current ??= href;
  return opened.current === undefined ? (
    <StatusMessage kind="error">
      <p>{t(noInboxCode)}</p>
    </StatusMessage>
  ) : (
    <OpenContacts href={opened.current} networkCode={character.networkCode} />
  );
}

/** What is open in front of the list. */
type Front =
  | { readonly show: 'contact'; readonly href: string }
  | { readonly show: 'new'; readonly target: ContactTarget };

/** Sends the player on when a request says that the session or the device is no longer known. */
function useLostAccess(networkCode: string): (code: string) => boolean {
  const navigate = useNavigate();
  return (code) => {
    if (code === characterSessionEndedCode) {
      const state: SignInLocationState = { arrival: 'sessionEnded' };
      navigate(networkSignInPath(networkCode), { replace: true, state: withoutAsking(state) });
      return true;
    }
    if (code === deviceNotRegisteredCode) {
      navigate(deviceRegistrationPath, { replace: true, state: withoutAsking() });
      return true;
    }
    return false;
  };
}

/** The close action of the last list read, kept so that a lost answer can be settled while the list loads again. */
function useContactRequests(client: ApiClient, load: Load<ContactList>): ClientRequests {
  const close = useRef<SirenAction | null>(null);
  if (load.state === 'loaded') {
    close.current = load.value.close;
  }
  return useMemo(
    () =>
      new ClientRequests(
        (action, values) => client.submitAction(action, values, { mayGiveUp: true }),
        (kind, requestId) => closeContactRequest(client, close.current!, kind, requestId),
      ),
    [client],
  );
}

/** The contact list, which can be read again in view or, when what it shows is known to be wrong, out of view. */
function useContactList(client: ApiClient, href: string) {
  const [read, setRead] = useState({ attempt: 0, inView: false });
  const load = useLoad(() => loadContacts(client, href), read.attempt);
  const last = useRef<ContactList | null>(null);
  if (load.state === 'loaded') {
    last.current = load.value;
  }
  const readAgain = (inView: boolean) =>
    setRead(({ attempt }) => ({ attempt: attempt + 1, inView }));
  return {
    load,
    last: last.current,
    shown: load.state === 'loading' && !read.inView ? null : last.current,
    refresh: () => readAgain(true),
    reload: () => readAgain(false),
  };
}

function OpenContacts({
  href,
  networkCode,
}: {
  readonly href: string;
  readonly networkCode: string;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const isLostAccess = useLostAccess(networkCode);
  const leave = useLeave();
  const [front, setFront] = useState<Front | null>(null);
  const [removed, setRemoved] = useState(false);
  const [search, setSearch] = useState('');
  const { load, last, shown, refresh, reload } = useContactList(client, href);
  const requests = useContactRequests(client, load);
  const drafts = useRef(0);
  const openings = useRef(0);
  const failedCode = load.state === 'failed' ? load.code : null;
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;

  useEffect(() => {
    if (failedCode !== null) {
      isLostAccessRef.current(failedCode);
    }
  }, [failedCode]);

  function openInFront(next: Front) {
    openings.current += 1;
    setRemoved(false);
    setFront(next);
  }

  function closeFront() {
    setFront(null);
    refresh();
  }

  function showRemoved() {
    setFront(null);
    setRemoved(true);
    reload();
  }

  function renderFront(list: ContactList, opened: Front) {
    const shared = {
      requests,
      isLostAccess,
      requestPreview: (text: string) => previewNotes(client, list.preview, text),
    };
    return opened.show === 'contact' ? (
      <ContactView
        {...shared}
        key={openings.current}
        href={opened.href}
        onChanged={refresh}
        onRemoved={showRemoved}
        onClose={closeFront}
      />
    ) : (
      <ContactForm
        {...shared}
        key={openings.current}
        target={opened.target}
        onSaved={(saved) => {
          if (saved === alreadyRemoved) {
            showRemoved();
          } else {
            openInFront({ show: 'contact', href: saved.href });
            refresh();
          }
        }}
        onCancel={closeFront}
        onReload={({ edit }) => openInFront({ show: 'contact', href: edit.href })}
      />
    );
  }

  return (
    <>
      {load.state === 'failed' && <LoadFailure code={load.code} onRetry={reload} />}
      {load.state !== 'failed' && shown === null && <LoadingLine />}
      {load.state !== 'failed' && shown !== null && (
        <ContactListPanel
          contacts={shown.contacts}
          search={search}
          removed={removed}
          onSearch={setSearch}
          onOpen={(contact) => openInFront({ show: 'contact', href: contact.href })}
          onAdd={() => {
            drafts.current += 1;
            openInFront({
              show: 'new',
              target: { state: 'new', subject: `draft-${drafts.current}`, add: shown.add },
            });
          }}
        />
      )}
      <FrontLayer
        open={front !== null}
        label={t(front?.show === 'new' ? 'contacts.add' : 'contacts.title')}
        onDismiss={() => leave(closeFront)}
      >
        {front !== null && last !== null && renderFront(last, front)}
      </FrontLayer>
    </>
  );
}
