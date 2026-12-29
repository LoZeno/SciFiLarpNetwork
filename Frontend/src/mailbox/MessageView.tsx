import { useEffect, useRef, useState, type ReactNode } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import { useLoad } from '../api/useLoad';
import { ContentDisplay } from '../content/ContentDisplay';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import type { SirenAction } from '../api/siren';
import { EncryptionMark } from '../encryption/EncryptionMark';
import { LoadingLine, LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { TitledPanel } from '../hud/TitledPanel';
import { formatDateTime, useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { FrontLayer } from '../signedIn/FrontLayer';
import { useLessProtectedCopy } from '../storage/lessProtectedCopy';
import { LessProtectedCopyQuestion } from '../storage/LessProtectedCopyQuestion';
import { StorageCopyNotice, useStorageCopies } from '../storage/storageCopies';
import { loadMessage, markRead, type OpenMessage, type ReceivedMessage } from './mailbox';
import { MessageHiding } from './MessageHiding';

/** The requests a message can make, each closed through its own area when an answer is lost. */
export interface MessageRequests {
  readonly hide: ClientRequests;
  readonly copy: ClientRequests;
}

/**
 * One message in a panel in front of the list: who sent it or whom it went to, when, its formatted text and its
 * attachments. Opening a received message marks it read. A received message never shows its other recipients.
 * `notices` say what the player has just done from it, such as a reply sent.
 */
export function MessageView({
  href,
  inboxLevel,
  requests,
  notices,
  mediaAddress,
  isLostAccess,
  onRead,
  onReply,
  onAddSender,
  onHidden,
  onClose,
}: {
  readonly href: string;
  readonly inboxLevel: number;
  readonly requests: MessageRequests;
  readonly notices: ReactNode;
  readonly mediaAddress: (mediaId: string) => string | null;
  readonly isLostAccess: (code: string) => boolean;
  /** The message was marked read, so the unread count changed. */
  readonly onRead: () => void;
  readonly onReply: (message: ReceivedMessage) => void;
  readonly onAddSender: (message: ReceivedMessage) => void;
  readonly onHidden: () => void;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [attempt, setAttempt] = useState(0);
  const load = useLoad(() => loadMessage(client, href), attempt);
  const failedCode = load.state === 'failed' ? load.code : null;
  const latest = useRef({ isLostAccess, onRead });
  latest.current = { isLostAccess, onRead };
  const unread = load.state === 'loaded' && load.value.view === 'inbox' && !load.value.isRead;
  const markReadAction = unread && load.value.view === 'inbox' ? load.value.markRead : null;

  useEffect(() => {
    if (failedCode !== null) {
      latest.current.isLostAccess(failedCode);
    }
  }, [failedCode]);

  useEffect(() => {
    if (markReadAction === null) {
      return;
    }
    markRead(client, markReadAction).then(
      () => latest.current.onRead(),
      (error: unknown) => latest.current.isLostAccess(errorCodeOf(error)),
    );
  }, [client, markReadAction]);

  return (
    <div className="front-panel">
      {load.state === 'failed' && (
        <LoadFailure code={load.code} onRetry={() => setAttempt((count) => count + 1)}>
          <HudButton onClick={onClose}>{t('common.close')}</HudButton>
        </LoadFailure>
      )}
      {load.state === 'loading' && <LoadingLine />}
      {load.state === 'loaded' && (
        <MessageDetails
          message={load.value}
          inboxLevel={inboxLevel}
          requests={requests}
          notices={notices}
          mediaAddress={mediaAddress}
          isLostAccess={isLostAccess}
          onReply={onReply}
          onAddSender={onAddSender}
          onHidden={onHidden}
          onClose={onClose}
        />
      )}
    </div>
  );
}

function MessageDetails({
  message,
  inboxLevel,
  requests,
  notices,
  mediaAddress,
  isLostAccess,
  onReply,
  onAddSender,
  onHidden,
  onClose,
}: {
  readonly message: OpenMessage;
  readonly inboxLevel: number;
  readonly requests: MessageRequests;
  readonly notices: ReactNode;
  readonly mediaAddress: (mediaId: string) => string | null;
  readonly isLostAccess: (code: string) => boolean;
  readonly onReply: (message: ReceivedMessage) => void;
  readonly onAddSender: (message: ReceivedMessage) => void;
  readonly onHidden: () => void;
  readonly onClose: () => void;
}) {
  const { t, locale } = useLocale();
  const [hiding, setHiding] = useState(false);
  /** A copy that waits for the player, since it would be less protected than the message. */
  const [waitingCopy, setWaitingCopy] = useState<SirenAction | null>(null);
  const client = useDeviceApiClient();
  const lessProtected = useLessProtectedCopy(
    client,
    message.href,
    message.lessProtectedCopy,
    inboxLevel,
  );
  const copies = useStorageCopies(requests.copy, isLostAccess);

  async function saveCopy(action: SirenAction) {
    const next = await copies.check(lessProtected);
    if (next === 'ask') {
      setWaitingCopy(action);
    } else if (next === 'save') {
      await copies.save(action);
    }
  }

  const [sentBefore, sentAfter = ''] = t('messages.sentAt').split('{0}');
  return (
    <TitledPanel title={message.title} className="mailbox-panel mailbox-message">
      <p className="mailbox-address">
        {message.view === 'inbox'
          ? t('messages.from').replace('{0}', message.senderAddress)
          : t('mailbox.to').replace('{0}', message.recipientAddresses.join(', '))}
      </p>
      <p>
        {sentBefore}
        <time dateTime={message.sentAtUtc}>
          {formatDateTime(new Date(message.sentAtUtc), locale)}
        </time>
        {sentAfter}
      </p>
      <EncryptionMark level={message.encryptionLevel} />
      <section className="mailbox-body" aria-label={t('messages.body')}>
        <ContentDisplay blocks={message.bodyBlocks} mediaAddress={mediaAddress} />
      </section>
      {message.attachments.length > 0 && (
        <section className="mailbox-attachments" aria-labelledby={`${message.messageId}-files`}>
          <h3 id={`${message.messageId}-files`}>{t('mailbox.attachments')}</h3>
          <ul>
            {message.attachments.map((attachment) => (
              <li key={attachment.attachmentId} className="mailbox-attachment hud-cut hud-frame">
                <h4>{attachment.title}</h4>
                <ContentDisplay blocks={attachment.bodyBlocks} mediaAddress={mediaAddress} />
                <div className="form-buttons">
                  <HudButton
                    aria-label={`${t('storage.saveToStorage')}: ${attachment.title}`}
                    disabled={copies.saving}
                    onClick={() => void saveCopy(attachment.save)}
                  >
                    {t('storage.saveToStorage')}
                  </HudButton>
                </div>
              </li>
            ))}
          </ul>
        </section>
      )}
      {notices}
      <StorageCopyNotice copies={copies} />
      <div className="form-buttons">
        {message.view === 'inbox' && (
          <>
            <HudButton variant="main" onClick={() => onReply(message)}>
              {t('mailbox.reply')}
            </HudButton>
            <HudButton onClick={() => onAddSender(message)}>{t('mailbox.addToContacts')}</HudButton>
          </>
        )}
        <HudButton disabled={copies.saving} onClick={() => void saveCopy(message.save)}>
          {t('storage.saveToStorage')}
        </HudButton>
        <HudButton onClick={() => setHiding(true)}>{t('mailbox.hide')}</HudButton>
        <HudButton onClick={onClose}>{t('common.close')}</HudButton>
        {copies.saving && <LoadingSign />}
      </div>
      <FrontLayer
        open={hiding}
        size="question"
        label={t('mailbox.hideConfirmation')}
        onDismiss={() => setHiding(false)}
      >
        <MessageHiding
          action={message.hide}
          requests={requests.hide}
          isLostAccess={isLostAccess}
          onHidden={onHidden}
          onCancel={() => setHiding(false)}
        />
      </FrontLayer>
      <LessProtectedCopyQuestion
        open={waitingCopy !== null}
        copy={lessProtected.copy}
        onSave={() => {
          if (waitingCopy !== null) {
            setWaitingCopy(null);
            void copies.save(waitingCopy);
          }
        }}
        onCancel={() => setWaitingCopy(null)}
      />
    </TitledPanel>
  );
}
