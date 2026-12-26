import { useState, type FormEvent } from 'react';
import { isRefusal, type ClientRequests } from '../api/clientRequests';
import { ContentEditor } from '../content/ContentEditor';
import type { RequestPreview } from '../content/useContentPreview';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { EncryptionLayer } from '../encryption/EncryptionLayer';
import { cancelEncryptionRequest, type EncryptionRequest } from '../encryption/encryptionRequest';
import { LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { HudField } from '../hud/HudField';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { FrontLayer } from '../signedIn/FrontLayer';
import { useSessionState, type SetSessionState } from '../signedIn/sessionMemory';
import { loadStorage } from '../storage/storage';
import { effectiveLevel } from '../storage/storageTree';
import { AttachmentPicker } from './AttachmentPicker';
import { ContactPicker } from './ContactPicker';
import type { Mailbox } from './mailbox';
import { sendDraft, wasSent } from './mailboxCommands';
import { AttachmentsAbove, MessageEncryption, type SendFailure } from './MessageEncryption';
import {
  addTypedRecipient,
  attach,
  attachmentLevelsChangedCode,
  attachmentsAbove,
  detach,
  editRecipient,
  markRefusal,
  pickContact,
  removeRecipient,
  type MessageDraft,
} from './messageDraft';
import { RecipientList } from './RecipientList';

type Picker = 'none' | 'contact' | 'file';

export type SendFailureKind = 'refused' | 'unknown';

/** A send without encryption that waits for the player, since it carries files that are more protected now. */
interface LevelQuestion {
  readonly isConfirmed: boolean;
  /** The levels the player saw before were out of date. */
  readonly hasChanged: boolean;
}

/**
 * Where a message or a reply is written. The draft lives in the session's memory, so closing the panel or changing
 * page keeps it, and nothing asks about it; a browser reload loses it, so `DraftUnloadWarning` warns first (SPEC-58). Every
 * refusal keeps the draft and marks what it named.
 */
export function ComposePanel({
  draft,
  setDraft,
  mailbox,
  requests,
  contactsHref,
  storageHref,
  requestPreview,
  isLostAccess,
  onSent,
  onFailed,
  onClose,
}: {
  readonly draft: MessageDraft;
  readonly setDraft: SetSessionState<MessageDraft | null>;
  readonly mailbox: Mailbox;
  readonly requests: ClientRequests;
  readonly contactsHref: string | null;
  readonly storageHref: string | null;
  readonly requestPreview: RequestPreview;
  readonly isLostAccess: (code: string) => boolean;
  /** The send of the draft `draftId` went out; it may no longer be the draft shown. */
  readonly onSent: (draftId: string) => void;
  /**
   * The send failed: `refused` when the server refused it, so it surely did not go out, `unknown` when it may still
   * have. The panel may have been dismissed meanwhile.
   */
  readonly onFailed: (failure: SendFailureKind) => void;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  // In the session's memory, so a panel shown again before the answer still waits for it.
  const [sendingId, setSendingId] = useSessionState<string | null>('mailbox.sending', () => null);
  const sending = sendingId !== null;
  // Also in the session's memory, so a send that fails after the panel was dismissed still says why once reopened.
  const [failed, setFailed] = useSessionState<SendFailure | null>(
    'mailbox.sendFailure',
    () => null,
  );
  const failure = failed?.draftId === draft.draftId ? failed : null;
  const [picker, setPicker] = useState<Picker>('none');
  const [encrypting, setEncrypting] = useState(false);
  const [question, setQuestion] = useState<LevelQuestion | null>(null);
  const client = useDeviceApiClient();

  const change = (update: (draft: MessageDraft) => MessageDraft) =>
    setDraft((current) => (current === null ? current : update(current)));
  const canAddRecipient = draft.recipients.length < mailbox.maximumRecipients;
  const canAttach = draft.attachments.length < mailbox.maximumAttachments;

  /** Changes this draft, and no other written after it. */
  const changeThis = (update: (draft: MessageDraft) => MessageDraft) =>
    setDraft((current) => (current?.draftId === draft.draftId ? update(current) : current));

  function dropEncryption() {
    if (draft.encryption !== null) {
      cancelEncryptionRequest(client, draft.encryption);
      changeThis((current) => ({ ...current, encryption: null }));
    }
  }

  function discard() {
    dropEncryption();
    setDraft(null);
  }

  /** The first send went out after all, so the player decides about this one, with a new encryption request. */
  function askAboutSecond(wantsEncryption: boolean) {
    dropEncryption();
    setEncrypting(false);
    changeThis((current) => ({ ...current, alreadySent: true, wantsEncryption }));
    // This draft is held back until the player decides, which a dismissed panel cannot ask.
    onFailed('unknown');
  }

  /** @returns whether an attached file is still more protected than a message without encryption. */
  async function readLevelsAgain(): Promise<boolean> {
    if (storageHref === null) {
      return false;
    }
    const { folders, files } = await loadStorage(client, storageHref);
    const levels = new Map(files.map((file) => [file.fileId, effectiveLevel(folders, file)]));
    changeThis((current) => ({
      ...current,
      attachments: current.attachments.map((file) => ({
        ...file,
        level: levels.get(file.fileId) ?? file.level,
      })),
    }));
    return draft.attachments.some(({ fileId, level }) => (levels.get(fileId) ?? level) > 0);
  }

  function fail(error: unknown) {
    const code = errorCodeOf(error);
    if (!isLostAccess(code)) {
      const isRefused = isRefusal(error);
      changeThis((current) => markRefusal(current, error));
      setFailed({ draftId: draft.draftId, code, isRefused });
      onFailed(isRefused ? 'refused' : 'unknown');
    }
  }

  /** @param encryption The approved request to send with; `null` sends without encryption. */
  async function send(isConfirmed: boolean, encryption: EncryptionRequest | null = null) {
    setSendingId(draft.draftId);
    setFailed(null);
    setQuestion(null);
    if (isConfirmed) {
      changeThis((current) => ({ ...current, alreadySent: false }));
    }
    try {
      const encryptionRequestId = encryption?.encryptionRequestId ?? null;
      const outcome = await sendDraft(requests, draft, isConfirmed, encryptionRequestId);
      setSendingId(null);
      if (outcome === 'alreadySent') {
        askAboutSecond(encryption !== null);
        return;
      }
      if (encryption === null) {
        dropEncryption();
      }
      onSent(draft.draftId);
    } catch (error: unknown) {
      if (errorCodeOf(error) === attachmentLevelsChangedCode) {
        const isAbove = await readLevelsAgain().catch(() => false);
        if (encryption === null && isAbove) {
          setQuestion({ isConfirmed, hasChanged: true });
        }
      }
      setSendingId(null);
      fail(error);
    }
  }

  /** Sends without encryption, after a warning about files that are more protected where they are now. */
  function sendPlain(isConfirmed: boolean) {
    if (attachmentsAbove(draft, 0).length > 0) {
      setQuestion({ isConfirmed, hasChanged: false });
    } else {
      void send(isConfirmed);
    }
  }

  /** **Encrypt and send**: an earlier send with no answer is closed first, as **Send** does. */
  async function encrypt() {
    setSendingId(draft.draftId);
    setFailed(null);
    try {
      if (await wasSent(requests, draft)) {
        askAboutSecond(true);
      } else {
        setEncrypting(true);
      }
    } catch (error: unknown) {
      fail(error);
    }
    setSendingId(null);
  }

  function sendSecond() {
    if (draft.wantsEncryption) {
      changeThis((current) => ({ ...current, alreadySent: false }));
      setEncrypting(true);
    } else {
      sendPlain(true);
    }
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    if (!sending && !draft.alreadySent) {
      sendPlain(false);
    }
  }

  return (
    <TitledPanel
      title={t(draft.replyToMessageId === null ? 'messages.newMessage' : 'messages.replyTitle')}
      className="mailbox-panel"
    >
      <form className="mailbox-form" noValidate onSubmit={submit}>
        <RecipientList
          draft={draft}
          disabled={sending}
          canAdd={canAddRecipient}
          onEdit={(key, address) => change((current) => editRecipient(current, key, address))}
          onRemove={(key) => change((current) => removeRecipient(current, key))}
          onAddAddress={() => change(addTypedRecipient)}
          onChooseContact={() => setPicker('contact')}
        />
        <HudField label={t('messages.title')}>
          <input
            type="text"
            autoComplete="off"
            maxLength={mailbox.maximumTitleLength}
            value={draft.title}
            disabled={sending}
            onChange={(event) => {
              const title = event.currentTarget.value;
              change((current) => ({ ...current, title }));
            }}
          />
        </HudField>
        <ContentEditor
          label={t('messages.body')}
          text={draft.body}
          disabled={sending}
          onChange={(body) => change((current) => ({ ...current, body }))}
          requestPreview={requestPreview}
        />
        <AttachmentList
          draft={draft}
          disabled={sending}
          canAttach={canAttach && storageHref !== null}
          onAttach={() => setPicker('file')}
          onDetach={(fileId) => change((current) => detach(current, fileId))}
        />
        {failure !== null && (
          <StatusMessage kind="error">
            <p>{t(errorMessageKey(failure.code))}</p>
          </StatusMessage>
        )}
        {draft.alreadySent ? (
          <StatusMessage kind="warning" role="alert">
            <p>{t('mailbox.alreadySent')}</p>
            <div className="form-buttons">
              <HudButton variant="main" disabled={sending} onClick={sendSecond}>
                {t('mailbox.sendToo')}
              </HudButton>
              <HudButton disabled={sending} onClick={discard}>
                {t('mailbox.discardDraft')}
              </HudButton>
              {sending && <LoadingSign />}
            </div>
          </StatusMessage>
        ) : (
          <div className="form-buttons">
            <HudButton variant="main" type="submit" disabled={sending}>
              {t('mailbox.send')}
            </HudButton>
            <HudButton disabled={sending} onClick={() => void encrypt()}>
              {t('encryption.encryptAndSend')}
            </HudButton>
            <HudButton disabled={sending} onClick={onClose}>
              {t('common.close')}
            </HudButton>
            <HudButton disabled={sending} onClick={discard}>
              {t('mailbox.discardDraft')}
            </HudButton>
            {sending && <LoadingSign />}
          </div>
        )}
      </form>
      <FrontLayer
        open={picker === 'contact' && contactsHref !== null}
        label={t('mailbox.chooseContact')}
        onDismiss={() => setPicker('none')}
      >
        {contactsHref !== null && (
          <ContactPicker
            href={contactsHref}
            onPick={(contact) => {
              change((current) => pickContact(current, contact));
              setPicker('none');
            }}
            onClose={() => setPicker('none')}
          />
        )}
      </FrontLayer>
      <FrontLayer
        open={picker === 'file' && storageHref !== null}
        label={t('mailbox.chooseFile')}
        onDismiss={() => setPicker('none')}
      >
        {storageHref !== null && (
          <AttachmentPicker
            href={storageHref}
            attachedFileIds={draft.attachments.map(({ fileId }) => fileId)}
            onPick={(file) => {
              change((current) => attach(current, file));
              setPicker('none');
            }}
            onClose={() => setPicker('none')}
          />
        )}
      </FrontLayer>
      <FrontLayer
        open={question !== null}
        size="question"
        label={t('encryption.sendAnyway')}
        onDismiss={() => setQuestion(null)}
      >
        {question !== null && (
          <StatusMessage kind="warning" role="alert">
            {question.hasChanged && <p>{t('encryption.levelsChanged')}</p>}
            <AttachmentsAbove attachments={attachmentsAbove(draft, 0)} />
            <div className="form-buttons">
              <HudButton variant="main" onClick={() => void send(question.isConfirmed)}>
                {t('encryption.sendAnyway')}
              </HudButton>
              <HudButton onClick={() => setQuestion(null)}>
                {t('encryption.backToMessage')}
              </HudButton>
            </div>
          </StatusMessage>
        )}
      </FrontLayer>
      <EncryptionLayer open={encrypting} label={t('encryption.encryptAndSend')}>
        {(dismiss) => (
          <MessageEncryption
            draft={draft}
            mailbox={mailbox}
            sending={sending}
            failure={failure}
            dismiss={dismiss}
            isLostAccess={isLostAccess}
            onHold={(encryption) => changeThis((current) => ({ ...current, encryption }))}
            onRefused={(error) => changeThis((current) => markRefusal(current, error))}
            onConfirm={(approved) => void send(false, approved)}
            onClose={() => setEncrypting(false)}
          />
        )}
      </EncryptionLayer>
    </TitledPanel>
  );
}

function AttachmentList({
  draft,
  disabled,
  canAttach,
  onAttach,
  onDetach,
}: {
  readonly draft: MessageDraft;
  readonly disabled: boolean;
  readonly canAttach: boolean;
  readonly onAttach: () => void;
  readonly onDetach: (fileId: string) => void;
}) {
  const { t } = useLocale();
  return (
    <fieldset className="mailbox-recipients">
      <legend>{t('mailbox.attachments')}</legend>
      {draft.attachments.length > 0 && (
        <ul>
          {draft.attachments.map((file) => {
            const isMissing = draft.marks.fileIds.includes(file.fileId);
            return (
              <li key={file.fileId} className="mailbox-recipient">
                <div className="mailbox-recipient-contact">
                  <span className="mailbox-recipient-name">{file.title}</span>
                  {isMissing && <p className="mailbox-mark">{t('mailbox.fileMissing')}</p>}
                </div>
                <HudButton
                  aria-label={`${t('mailbox.removeAttachment')}: ${file.title}`}
                  disabled={disabled}
                  onClick={() => onDetach(file.fileId)}
                >
                  {t('mailbox.removeAttachment')}
                </HudButton>
              </li>
            );
          })}
        </ul>
      )}
      <div className="form-buttons">
        <HudButton disabled={disabled || !canAttach} onClick={onAttach}>
          {t('mailbox.attachFile')}
        </HudButton>
      </div>
    </fieldset>
  );
}
