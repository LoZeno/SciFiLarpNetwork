import { useEffect, useRef, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { ApiError, type ApiClient } from '../api/client';
import { contactsRelation, mailboxRelation, storageRelation, type SirenAction } from '../api/siren';
import { useLoad } from '../api/useLoad';
import type { RequestPreview } from '../content/useContentPreview';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { cancelEncryptionRequest } from '../encryption/encryptionRequest';
import { NodeProtection } from '../encryption/NodeProtection';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { SuccessNotice } from '../hud/SuccessNotice';
import { useLocale } from '../i18n/LocaleProvider';
import type { MessageKey } from '../i18n/messages';
import { characterLink, type SignedInCharacter } from '../networks/characterSession';
import { LoadFailure } from '../networks/PlayerShell';
import { FrontLayer } from '../signedIn/FrontLayer';
import { useSessionState } from '../signedIn/sessionMemory';
import { useSignedInCharacter } from '../signedIn/signedInCharacter';
import { useLeave } from '../signedIn/unsavedText';
import { useLostAccess } from '../signedIn/useLostAccess';
import {
  closeStorageRequest,
  loadStorage,
  previewBody,
  storageMediaAddress,
  type Storage,
} from '../storage/storage';
import { ComposePanel, type SendFailureKind } from './ComposePanel';
import {
  loadMessagePage,
  messageHref,
  type Mailbox,
  type MessagePage,
  type ReceivedMessage,
} from './mailbox';
import { MailboxListPanel, placeSearch, type MailboxPlace } from './MailboxListPanel';
import { isSamePlace, useMailboxNotice } from './mailboxNotice';
import { newClientRequests, usePageRequests, useSendingDraftId } from './mailboxRequests';
import { MessageView } from './MessageView';
import {
  hasContent,
  mailboxDraftKey,
  newDraft,
  replyDraft,
  type MessageDraft,
} from './messageDraft';
import { SenderContactForm, type SenderSaved } from './SenderContactForm';
import { useMailbox } from './useMailbox';

const noInboxCode = 'errors.noSenderInbox';

/** The signed-in character's messages in the inbox of the signed-in network (WEBFORM-33). */
export function MailboxPage() {
  const { t } = useLocale();
  const character = useSignedInCharacter();
  const href = characterLink(character, mailboxRelation);
  const opened = useRef(href);
  opened.current ??= href;
  return opened.current === null ? (
    <StatusMessage kind="error">
      <p>{t(noInboxCode)}</p>
    </StatusMessage>
  ) : (
    <OpenMailbox href={opened.current} character={character} />
  );
}

/** The view, page and open message, which the page's address keeps, so a reload opens the same ones. */
function readPlace(search: URLSearchParams): MailboxPlace {
  const page = Number(search.get('page'));
  return {
    view: search.get('view') === 'sent' ? 'sent' : 'inbox',
    pageNumber: Number.isInteger(page) && page > 0 ? page : 1,
    messageId: search.get('message'),
  };
}

/**
 * What the page reads from the Storage: where pictures load, the preview of a body, and the close action of a lost
 * **Save to Storage**. A mailbox works without it.
 * @param changes Counts the mailbox's changes; a read that failed, as one may on a weak network, is tried again on
 * the next one, and on the next preview.
 */
function useStorageParts(client: ApiClient, href: string | null, changes: number) {
  const [storage, setStorage] = useState<Storage | null>(null);
  const reading = useRef<Promise<Storage | null> | null>(null);
  const read = useRef(() => Promise.resolve<Storage | null>(null));
  read.current = () => {
    reading.current ??= (href === null ? Promise.resolve(null) : loadStorage(client, href)).then(
      (loaded) => {
        setStorage(loaded);
        return loaded;
      },
      (error: unknown) => {
        reading.current = null;
        throw error;
      },
    );
    return reading.current;
  };
  useEffect(() => {
    read.current().catch(() => undefined);
  }, [changes]);
  const requestPreview: RequestPreview = (body) =>
    read
      .current()
      .then((loaded) =>
        loaded === null
          ? Promise.reject(new ApiError(404, 'errors.notFound'))
          : previewBody(client, loaded.preview, null, body),
      );
  return {
    storage,
    requestPreview,
    mediaAddress: storageMediaAddress(storage?.mediaContent ?? null),
  };
}

/**
 * The client request ids of sends. They live as long as the draft, in the session's memory, so a send whose answer
 * was lost is always closed before the draft goes out again, even after a page change.
 */
function useSendRequests(client: ApiClient, mailbox: Mailbox | null) {
  const [close] = useSessionState<{ current: SirenAction | null }>('mailbox.sendClose', () => ({
    current: null,
  }));
  if (mailbox !== null) {
    close.current = mailbox.close;
  }
  const [requests] = useSessionState('mailbox.sendRequests', () =>
    newClientRequests(client, close),
  );
  return requests;
}

/**
 * A list page that is read again on a change stays in view meanwhile; another page or view loads afresh.
 * @param attempt Changes whenever the page is to be read again.
 */
function useMessagePage(
  client: ApiClient,
  mailbox: Mailbox | null,
  place: MailboxPlace,
  attempt: number,
  isLostAccess: (code: string) => boolean,
) {
  const load = useLoad(
    () =>
      mailbox === null
        ? new Promise<MessagePage>(() => undefined)
        : loadMessagePage(client, mailbox, place.view, place.pageNumber),
    attempt,
  );
  const last = useRef<{ readonly key: string; readonly page: MessagePage } | null>(null);
  const key = `${place.view} ${place.pageNumber}`;
  if (load.state === 'loaded') {
    // Kept under the page the server answered with, which the address then follows.
    last.current = { key: `${place.view} ${load.value.pageNumber}`, page: load.value };
  }
  const failedCode = load.state === 'failed' ? load.code : null;
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;
  useEffect(() => {
    if (failedCode !== null) {
      isLostAccessRef.current(failedCode);
    }
  }, [failedCode]);
  return { load, shown: last.current?.key === key ? last.current.page : null };
}

function OpenMailbox({
  href,
  character,
}: {
  readonly href: string;
  readonly character: SignedInCharacter;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const leave = useLeave();
  const isLostAccess = useLostAccess(character.networkCode);
  const [search, setSearch] = useSearchParams();
  const place = readPlace(search);
  const mailbox = useMailbox(client, href, isLostAccess);
  const contactsHref = characterLink(character, contactsRelation);
  const storageHref = characterLink(character, storageRelation);
  const { storage, requestPreview, mediaAddress } = useStorageParts(
    client,
    storageHref,
    mailbox.changes,
  );
  const sendRequests = useSendRequests(client, mailbox.last);
  const hide = usePageRequests(client);
  const copy = usePageRequests(client, closeStorageRequest);
  const contacts = usePageRequests(client);
  const protection = usePageRequests(client);
  protection.close.current = mailbox.last?.close ?? protection.close.current;
  hide.close.current = mailbox.last?.close ?? hide.close.current;
  copy.close.current = storage?.close ?? copy.close.current;
  const [draft, setDraft] = useSessionState<MessageDraft | null>(mailboxDraftKey, () => null);
  const [composing, setComposing] = useSessionState('mailbox.composing', () => false);
  const [sendingId] = useSendingDraftId();
  const [replacement, setReplacement] = useState<MessageDraft | null>(null);
  const [sender, setSender] = useState<ReceivedMessage | null>(null);
  const {
    notice,
    show: showNotice,
    move: moveNotice,
    clear: clearNotice,
  } = useMailboxNotice(place);
  // In the session's memory, so a send that failed while the player was on another page is still told on return.
  const [sendFailure, setSendFailure] = useSessionState<SendFailureKind | null>(
    'mailbox.sendFailureNotice',
    () => null,
  );
  // Also there, as the answer may come after the player left Messages and came back: the page shown then tells it.
  const [sendAnswer, setSendAnswer] = useSessionState<SendAnswer | null>(
    'mailbox.sendAnswer',
    () => null,
  );
  const [refreshes, setRefreshes] = useState(0);
  const listAttempt = `${place.view} ${place.pageNumber} ${mailbox.last === null} ${mailbox.changes} ${refreshes}`;
  const listAttempts = useRef({ key: listAttempt, count: 0 });
  if (listAttempts.current.key !== listAttempt) {
    listAttempts.current = { key: listAttempt, count: listAttempts.current.count + 1 };
  }
  const page = useMessagePage(
    client,
    mailbox.last,
    place,
    listAttempts.current.count,
    isLostAccess,
  );
  const last = mailbox.last;
  const isComposing = composing && draft !== null;
  const answeredPage = page.load.state === 'loaded' ? page.load.value.pageNumber : null;
  const shownNow = useRef({ place, sender, mounted: false });
  shownNow.current.place = place;
  shownNow.current.sender = sender;
  useEffect(() => {
    const shown = shownNow.current;
    shown.mounted = true;
    return () => {
      shown.mounted = false;
    };
  }, []);

  useEffect(() => {
    // The panel shown again says why the send was refused, so the notice has done its job.
    if (isComposing) {
      setSendFailure(null);
    }
  }, [isComposing, setSendFailure]);

  const tellSendAnswer = useRef((_answer: SendAnswer) => undefined as void);
  tellSendAnswer.current = (answer) => {
    if (answer === 'sent') {
      showNotice('mailbox.messageSent', place);
      changed();
    } else if (!isComposing) {
      // Only a panel the player dismissed cannot say why itself.
      setSendFailure(answer);
    }
  };
  useEffect(() => {
    if (sendAnswer !== null) {
      setSendAnswer(null);
      tellSendAnswer.current(sendAnswer);
    }
  }, [sendAnswer, setSendAnswer]);

  /** The place of a message just hidden, while the address still names it. */
  const leaving = useRef<MailboxPlace | null>(null);
  useEffect(() => {
    // The list can be read again before the address changes; following it then would open the hidden message again.
    if (leaving.current !== null && isSamePlace(leaving.current, place)) {
      return;
    }
    leaving.current = null;
    // A page past the end, as one becomes when its last message is hidden, is answered with the last page there is.
    if (answeredPage !== null && answeredPage !== place.pageNumber) {
      const answered = { ...place, pageNumber: answeredPage };
      moveNotice(place, answered);
      setSearch(placeSearch(answered), { replace: true });
    }
  });

  function goTo(next: MailboxPlace) {
    setSearch(placeSearch(next));
  }

  function changed() {
    mailbox.reload();
    setRefreshes((count) => count + 1);
  }

  function startDraft(next: MessageDraft) {
    clearNotice();
    if (draft !== null && hasContent(draft)) {
      setReplacement(next);
    } else {
      setDraft(next);
      setComposing(true);
    }
  }

  /** A late answer must not move a player who has gone on to another message, view or page. */
  function hidden(at: MailboxPlace) {
    changed();
    const now = shownNow.current;
    if (!now.mounted || now.place.view !== at.view || now.place.messageId !== at.messageId) {
      return;
    }
    const list = { ...now.place, messageId: null };
    leaving.current = now.place;
    goTo(list);
    showNotice('mailbox.hidden', list);
  }

  /** A late answer must not close the form the player has since opened for another sender. */
  function addedSender(saved: SenderSaved, messageId: string) {
    const shown = shownNow.current.sender;
    if (shown !== null && shown.messageId !== messageId) {
      return;
    }
    setSender(null);
    showNotice(
      saved === 'added' ? 'mailbox.addedToContacts' : 'mailbox.linkedContact',
      shownNow.current.place,
    );
  }

  // Shown in front: in the open message when there is one, as the list behind it is out of reach.
  const notices = (
    <>
      {notice !== null && (
        <SuccessNotice key={notice.id} onClose={clearNotice}>
          <p>{t(notice.text)}</p>
        </SuccessNotice>
      )}
      {sendFailure !== null && (
        <SendFailedNotice failure={sendFailure} onClose={() => setSendFailure(null)} />
      )}
    </>
  );
  const failedCode = mailbox.load.state === 'failed' ? mailbox.load.code : null;
  return (
    <>
      {last === null && failedCode !== null && (
        <LoadFailure code={failedCode} onRetry={mailbox.reload} />
      )}
      {last !== null && (
        <MailboxListPanel
          place={place}
          protection={
            <NodeProtection
              node={{
                kind: 'inbox',
                level: last.protectionLevel,
                requestEncryption: last.requestInboxEncryption,
                encrypt: last.encryptInbox,
              }}
              requests={protection.requests}
              isLostAccess={isLostAccess}
              onChanged={mailbox.reload}
            />
          }
          unreadCount={last.unreadCount}
          shown={page.shown}
          failure={failedCode ?? (page.load.state === 'failed' ? page.load.code : null)}
          notices={place.messageId === null ? notices : null}
          hasDraft={draft !== null}
          onRetry={changed}
          onWrite={() => {
            clearNotice();
            if (draft === null) {
              setDraft(newDraft(last));
            }
            setComposing(true);
          }}
        />
      )}
      {last === null && failedCode === null && <LoadingLine />}
      <FrontLayer
        open={last !== null && place.messageId !== null}
        label={t('mailbox.title')}
        onDismiss={() => goTo({ ...place, messageId: null })}
      >
        {last !== null && place.messageId !== null && (
          <MessageView
            key={`${place.view} ${place.messageId}`}
            href={messageHref(last, place.view, place.messageId)}
            inbox={{ level: last.protectionLevel, isUpToDate: mailbox.load.state === 'loaded' }}
            requests={{ hide: hide.requests, copy: copy.requests }}
            notices={notices}
            mediaAddress={mediaAddress}
            isLostAccess={isLostAccess}
            onRead={changed}
            onReply={(message) => startDraft(replyDraft(last, message))}
            onAddSender={setSender}
            onHidden={() => hidden(place)}
            onClose={() => goTo({ ...place, messageId: null })}
          />
        )}
      </FrontLayer>
      <FrontLayer
        open={last !== null && isComposing}
        label={t('mailbox.write')}
        onDismiss={() => setComposing(false)}
      >
        {last !== null && draft !== null && (
          <ComposePanel
            draft={draft}
            setDraft={setDraft}
            mailbox={last}
            requests={sendRequests}
            contactsHref={contactsHref}
            storageHref={storageHref}
            requestPreview={requestPreview}
            isLostAccess={isLostAccess}
            onSent={(sentId) => {
              // The player may have written another message meanwhile; only the one sent is done. With no draft the
              // panel is closed, and the next draft opens it again.
              setDraft((current) => (current?.draftId === sentId ? null : current));
              // A late answer is confirmed where the player is now, not in the view they have left.
              setSendAnswer('sent');
            }}
            onFailed={setSendAnswer}
            onClose={() => setComposing(false)}
          />
        )}
      </FrontLayer>
      <FrontLayer
        open={sender !== null && contactsHref !== null}
        label={t('mailbox.addToContacts')}
        onDismiss={() => leave(() => setSender(null))}
      >
        {sender !== null && contactsHref !== null && (
          <SenderContactForm
            message={sender}
            contactsHref={contactsHref}
            requests={contacts.requests}
            isLostAccess={isLostAccess}
            onListRead={(list) => {
              contacts.close.current = list.close;
            }}
            onSaved={(saved) => addedSender(saved, sender.messageId)}
            onCancel={() => setSender(null)}
          />
        )}
      </FrontLayer>
      <DraftReplacement
        replacement={replacement}
        onReplace={(next) => {
          setReplacement(null);
          // Cancelling could overtake a send on its way, and make the server refuse it.
          if (draft !== null && draft.encryption !== null && sendingId !== draft.draftId) {
            cancelEncryptionRequest(client, draft.encryption);
          }
          setDraft(next);
          setComposing(true);
        }}
        onKeep={() => {
          setReplacement(null);
          setComposing(true);
        }}
        onCancel={() => setReplacement(null)}
      />
    </>
  );
}

type SendAnswer = 'sent' | SendFailureKind;

const failureTexts: Readonly<Record<SendFailureKind, MessageKey>> = {
  refused: 'mailbox.messageNotSent',
  unknown: 'mailbox.messageMaybeNotSent',
};

/** Stays until the player closes it or opens the message again, unlike a success notice. */
function SendFailedNotice({
  failure,
  onClose,
}: {
  readonly failure: SendFailureKind;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  return (
    <StatusMessage kind="error">
      <p>{t(failureTexts[failure])}</p>
      <div className="form-buttons">
        <HudButton onClick={onClose}>{t('common.close')}</HudButton>
      </div>
    </StatusMessage>
  );
}

/** Asks before a reply takes the place of an unsent message that holds text. */
function DraftReplacement({
  replacement,
  onReplace,
  onKeep,
  onCancel,
}: {
  readonly replacement: MessageDraft | null;
  readonly onReplace: (draft: MessageDraft) => void;
  readonly onKeep: () => void;
  readonly onCancel: () => void;
}) {
  const { t } = useLocale();
  return (
    <FrontLayer
      open={replacement !== null}
      size="question"
      label={t('mailbox.replaceDraft')}
      onDismiss={onCancel}
    >
      <StatusMessage kind="warning" role="alert">
        <p>{t('mailbox.replaceDraft')}</p>
        <div className="form-buttons">
          <HudButton variant="main" onClick={() => replacement !== null && onReplace(replacement)}>
            {t('mailbox.discardDraft')}
          </HudButton>
          <HudButton onClick={onKeep}>{t('mailbox.openDraft')}</HudButton>
        </div>
      </StatusMessage>
    </FrontLayer>
  );
}
