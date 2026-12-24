import { useState, type FormEvent } from 'react';
import { isRefusal, type ClientRequests } from '../api/clientRequests';
import { ContentEditor } from '../content/ContentEditor';
import type { RequestPreview } from '../content/useContentPreview';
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
import { AttachmentPicker } from './AttachmentPicker';
import { ContactPicker } from './ContactPicker';
import type { Mailbox } from './mailbox';
import { sendDraft } from './mailboxCommands';
import {
  addTypedRecipient,
  attach,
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

/** Why the last send of the draft `draftId` was refused. */
interface SendFailure {
  readonly draftId: string;
  readonly code: string;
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
  const failure = failed?.draftId === draft.draftId ? failed.code : null;
  const [picker, setPicker] = useState<Picker>('none');

  const change = (update: (draft: MessageDraft) => MessageDraft) =>
    setDraft((current) => (current === null ? current : update(current)));
  const canAddRecipient = draft.recipients.length < mailbox.maximumRecipients;
  const canAttach = draft.attachments.length < mailbox.maximumAttachments;

  async function send(isConfirmed: boolean) {
    const sent = draft.draftId;
    /** Changes the draft that was sent, and no other written after it. */
    const changeSent = (update: (draft: MessageDraft) => MessageDraft) =>
      setDraft((current) => (current?.draftId === sent ? update(current) : current));
    setSendingId(sent);
    setFailed(null);
    if (isConfirmed) {
      changeSent((current) => ({ ...current, alreadySent: false }));
    }
    try {
      const outcome = await sendDraft(requests, draft, isConfirmed);
      setSendingId(null);
      if (outcome === 'alreadySent') {
        changeSent((current) => ({ ...current, alreadySent: true }));
        // This draft is held back until the player decides, which a dismissed panel cannot ask.
        onFailed('unknown');
        return;
      }
      onSent(sent);
    } catch (error: unknown) {
      setSendingId(null);
      const code = errorCodeOf(error);
      if (isLostAccess(code)) {
        return;
      }
      changeSent((current) => markRefusal(current, error));
      setFailed({ draftId: sent, code });
      onFailed(isRefusal(error) ? 'refused' : 'unknown');
    }
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    if (!sending && !draft.alreadySent) {
      void send(false);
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
            <p>{t(errorMessageKey(failure))}</p>
          </StatusMessage>
        )}
        {draft.alreadySent ? (
          <StatusMessage kind="warning" role="alert">
            <p>{t('mailbox.alreadySent')}</p>
            <div className="form-buttons">
              <HudButton variant="main" disabled={sending} onClick={() => void send(true)}>
                {t('mailbox.sendToo')}
              </HudButton>
              <HudButton disabled={sending} onClick={() => setDraft(null)}>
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
            <HudButton disabled={sending} onClick={onClose}>
              {t('common.close')}
            </HudButton>
            <HudButton disabled={sending} onClick={() => setDraft(null)}>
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
              change((current) => attach(current, { fileId: file.fileId, title: file.title }));
              setPicker('none');
            }}
            onClose={() => setPicker('none')}
          />
        )}
      </FrontLayer>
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
