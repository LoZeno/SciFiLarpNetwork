import { useEffect, useId, useState, type ReactNode } from 'react';
import type { SirenAction } from '../api/siren';
import { ContentDisplay } from '../content/ContentDisplay';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine, LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import type { MailboxView } from '../mailbox/mailbox';
import { OpenMessageOrigin } from '../mailbox/MessageOrigin';
import { LoadFailure } from '../networks/PlayerShell';
import { storageMediaAddress } from '../storage/storage';
import { openBreachMessage, type OpenBreachMessage } from './breachMessages';
import { DatapadCopyNotice, useDatapadCopies, type CopySource } from './datapadCopies';
import { useBreachLoad } from './useBreachLoad';

interface MessageViewProps {
  readonly view: MailboxView;
  /** The datapad that takes the copies; `null` until one is chosen. */
  readonly datapadName: string | null;
  readonly isLostAccess: (code: string) => boolean;
  /** Leads back to the list. */
  readonly back: ReactNode;
}

/** One open message of a breached inbox, with its attachments. */
export function BreachMessageView({
  inboxHref,
  placeId,
  ...view
}: MessageViewProps & { readonly inboxHref: string; readonly placeId: string }) {
  const client = useDeviceApiClient();
  const [attempt, setAttempt] = useState(0);
  const load = useBreachLoad(
    () => openBreachMessage(client, inboxHref, placeId),
    attempt,
    view.isLostAccess,
  );
  const readAgain = () => setAttempt((count) => count + 1);

  if (load.state === 'loading') {
    return <LoadingLine />;
  }
  return load.state === 'failed' ? (
    <LoadFailure code={load.code} onRetry={readAgain}>
      {view.back}
    </LoadFailure>
  ) : (
    <MessageDetails message={load.value} onGone={readAgain} {...view} />
  );
}

function MessageDetails({
  message,
  view,
  datapadName,
  isLostAccess,
  onGone,
  back,
}: MessageViewProps & {
  readonly message: OpenBreachMessage;
  /** The message is no longer open to the hacker, so it is read again. */
  readonly onGone: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const attachmentsId = useId();
  const { placeId, attachments, markDecoded } = message;
  const isDecoding = markDecoded !== null;
  const mediaAddress = storageMediaAddress(message.mediaContent);
  const copying = { datapadName, isLostAccess, onGone };

  useEffect(() => {
    if (markDecoded !== null) {
      // Without an answer the text only decodes once more, the next time it is read.
      client.submitAction(markDecoded, {}).catch(() => undefined);
    }
  }, [client, markDecoded]);

  return (
    <TitledPanel title={message.title} className="network-panel">
      <OpenMessageOrigin view={view} addresses={message.addresses} sentAtUtc={message.sentAtUtc} />
      {message.isHidden && <p className="tree-item-mark">{t('breach.hidden')}</p>}
      <section className="mailbox-body" aria-label={t('messages.body')}>
        <ContentDisplay
          blocks={message.bodyBlocks}
          mediaAddress={mediaAddress}
          isDecoding={isDecoding}
        />
      </section>
      {datapadName === null && <p>{t('breach.chooseDatapadForMessage')}</p>}
      <CopyButton
        source={{ kind: 'message', id: placeId }}
        action={message.copyToDatapad}
        {...copying}
      />
      {attachments.length > 0 && (
        <section className="mailbox-attachments" aria-labelledby={attachmentsId}>
          <h3 id={attachmentsId}>{t('mailbox.attachments')}</h3>
          <ul>
            {attachments.map(({ attachmentId, title, bodyBlocks, copyToDatapad }) => (
              <li key={attachmentId} className="mailbox-attachment hud-cut hud-frame">
                <h4>{title}</h4>
                <ContentDisplay
                  blocks={bodyBlocks}
                  mediaAddress={mediaAddress}
                  isDecoding={isDecoding}
                />
                <CopyButton
                  source={{ kind: 'message', id: placeId, attachmentId }}
                  action={copyToDatapad}
                  attachmentTitle={title}
                  {...copying}
                />
              </li>
            ))}
          </ul>
        </section>
      )}
      <div className="form-buttons">{back}</div>
    </TitledPanel>
  );
}

/** **Copy to datapad** of the message, or of one of its attachments, with what came of it. */
function CopyButton({
  source,
  action,
  attachmentTitle,
  datapadName,
  isLostAccess,
  onGone,
}: {
  readonly source: CopySource;
  readonly action: SirenAction;
  readonly attachmentTitle?: string;
  readonly datapadName: string | null;
  readonly isLostAccess: (code: string) => boolean;
  readonly onGone: () => void;
}) {
  const { t } = useLocale();
  const copies = useDatapadCopies(source, action, datapadName, isLostAccess, onGone);
  const label = t('breach.copyToDatapad');
  return (
    <>
      <DatapadCopyNotice copies={copies} />
      <div className="form-buttons">
        <HudButton
          {...(attachmentTitle === undefined
            ? { variant: 'main' as const }
            : { 'aria-label': `${label}: ${attachmentTitle}` })}
          disabled={copies.copying || datapadName === null}
          onClick={() => void copies.copy()}
        >
          {label}
        </HudButton>
        {copies.copying && <LoadingSign />}
      </div>
    </>
  );
}
