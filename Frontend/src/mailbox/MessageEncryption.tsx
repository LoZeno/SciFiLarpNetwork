import type { RefObject } from 'react';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { EncryptionProgress } from '../encryption/EncryptionProgress';
import { requestEncryption, type EncryptionRequest } from '../encryption/encryptionRequest';
import { useEncryptionRequest } from '../encryption/useEncryptionRequest';
import { LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import type { Mailbox } from './mailbox';
import {
  attachmentLevelsChangedCode,
  attachmentsAbove,
  sendValues,
  type DraftAttachment,
  type MessageDraft,
} from './messageDraft';

/** Why the last send of a draft failed; without a refusal the message may still have been sent. */
export interface SendFailure {
  readonly draftId: string;
  readonly code: string;
  readonly isRefused: boolean;
}

/**
 * **Encrypt and send** (WEBFORM-33): asks for a helper, then shows the message's level and sends only when the sender
 * confirms. **Back to message** keeps the request with the draft; closing the pop-over gives it up. Both keep the draft.
 */
export function MessageEncryption({
  draft,
  mailbox,
  sending,
  failure,
  dismiss,
  isLostAccess,
  onHold,
  onStartAgain,
  onRefused,
  onConfirm,
  onClose,
}: {
  readonly draft: MessageDraft;
  readonly mailbox: Mailbox;
  readonly sending: boolean;
  readonly failure: SendFailure | null;
  readonly dismiss: RefObject<() => void>;
  readonly isLostAccess: (code: string) => boolean;
  /** Keeps the request with the draft, or takes it away. */
  readonly onHold: (request: EncryptionRequest | null) => void;
  /** The sender asked for a new request, so why the last send failed no longer matters. */
  readonly onStartAgain: () => void;
  /** The server found something in the draft that cannot be sent. */
  readonly onRefused: (error: unknown) => void;
  readonly onConfirm: (approved: EncryptionRequest) => void;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const requesting = useEncryptionRequest({
    client,
    held: draft.encryption,
    hold: onHold,
    create: () => requestEncryption(client, mailbox.requestEncryption, sendValues(draft)),
    isPaused: sending || failure?.isRefused === false,
    isLostAccess,
    onRefused,
  });

  function giveUp() {
    if (!sending) {
      requesting.cancel();
      onHold(null);
      onClose();
    }
  }
  dismiss.current = giveUp;

  function startAgain() {
    onStartAgain();
    requesting.start();
  }

  return (
    <div className="front-panel">
      <TitledPanel title={t('encryption.encryptAndSend')} className="encryption-panel">
        {failure !== null && (
          <StatusMessage kind="error">
            <p>
              {t(
                failure.code === attachmentLevelsChangedCode
                  ? 'encryption.levelsChanged'
                  : errorMessageKey(failure.code),
              )}
            </p>
          </StatusMessage>
        )}
        <EncryptionProgress
          requesting={{ ...requesting, start: startAgain }}
          isLostAccess={isLostAccess}
        >
          {(approved) => (
            <Confirmation
              level={approved.level ?? 0}
              attachments={attachmentsAbove(draft, approved.level ?? 0)}
              sending={sending}
              onConfirm={() => onConfirm(approved)}
            />
          )}
        </EncryptionProgress>
        <div className="form-buttons">
          <HudButton disabled={sending} onClick={onClose}>
            {t('encryption.backToMessage')}
          </HudButton>
          <HudButton disabled={sending} onClick={giveUp}>
            {t('common.close')}
          </HudButton>
        </div>
      </TitledPanel>
    </div>
  );
}

function Confirmation({
  level,
  attachments,
  sending,
  onConfirm,
}: {
  readonly level: number;
  readonly attachments: readonly DraftAttachment[];
  readonly sending: boolean;
  readonly onConfirm: () => void;
}) {
  const { t } = useLocale();
  return (
    <>
      <p role="status">{t('encryption.messageLevel').replace('{0}', String(level))}</p>
      {attachments.length > 0 && (
        <StatusMessage kind="warning" role="alert">
          <AttachmentsAbove attachments={attachments} />
        </StatusMessage>
      )}
      <div className="form-buttons">
        <HudButton variant="main" disabled={sending} onClick={onConfirm}>
          {t(attachments.length > 0 ? 'encryption.sendAnyway' : 'encryption.encryptAndSend')}
        </HudButton>
        {sending && <LoadingSign />}
      </div>
    </>
  );
}

/** Warns that these attachments are more protected where they are now than in the message. */
export function AttachmentsAbove({
  attachments,
}: {
  readonly attachments: readonly DraftAttachment[];
}) {
  const { t } = useLocale();
  return (
    <>
      <p>{t('encryption.attachmentsAbove')}</p>
      <ul>
        {attachments.map(({ fileId, title, level }) => (
          <li key={fileId}>
            {t('encryption.attachmentLevel')
              .replace('{1}', String(level))
              .replace('{0}', () => title)}
          </li>
        ))}
      </ul>
    </>
  );
}
