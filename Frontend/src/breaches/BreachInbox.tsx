import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { EncryptionMark } from '../encryption/EncryptionMark';
import type { HackedTarget } from '../hacking/HackingChallengeLayer';
import type { ChallengeTarget } from '../hacking/hackingChallenge';
import { RunningChallengeOffer } from '../hacking/RunningChallengeOffer';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { ListPaging } from '../hud/ListPaging';
import { LockMark } from '../hud/LockMark';
import { TitledPanel } from '../hud/TitledPanel';
import { formatDateTime, useLocale } from '../i18n/LocaleProvider';
import type { MessageKey } from '../i18n/messages';
import type { MailboxView } from '../mailbox/mailbox';
import { MessageRowOrigin, useAddressText } from '../mailbox/MessageOrigin';
import { LoadFailure } from '../networks/PlayerShell';
import type { BreachedPlaceProps } from './BreachedNetworkPage';
import { loadBreachMessages, type BreachMessage } from './breachMessages';
import { BreachMessageView } from './BreachMessageView';
import { nodeSearch, placeAtNode, type GoToNodePlace, type NodePlace } from './breachNode';
import type { NodeHacking } from './NodeChallenge';
import { useBreachLoad } from './useBreachLoad';

const views: readonly MailboxView[] = ['inbox', 'sent'];

const emptyTexts: Readonly<Record<MailboxView, MessageKey>> = {
  inbox: 'mailbox.emptyInbox',
  sent: 'breach.noSentMessages',
};

/** A longer name would push the timed game down the page. The hacking log names as many. */
const namedRecipients = 3;

interface InboxProps extends BreachedPlaceProps {
  readonly inboxHref: string;
  readonly viewHrefs: Readonly<Record<MailboxView, string>>;
  /** The open inbox, and the message of it that is read. */
  readonly place: NodePlace;
  readonly onPlace: GoToNodePlace;
  readonly hacking: NodeHacking;
  readonly title: string;
  readonly datapadName: string | null;
}

/** The messages of an open inbox, or one of them (WEBFORM-12). The hacker can change nothing. */
export function BreachInbox(inbox: InboxProps) {
  const { inboxHref, title, place, onPlace, hacking, datapadName, isLostAccess } = inbox;
  const { t } = useLocale();
  if (place.messageId !== null) {
    // A message just hacked waits until the panel in front of it is closed, so the hacker sees its text decode.
    return hacking.isIdle ? (
      <BreachMessageView
        key={place.messageId}
        inboxHref={inboxHref}
        placeId={place.messageId}
        view={place.view}
        datapadName={datapadName}
        isLostAccess={isLostAccess}
        back={
          <HudButton onClick={() => onPlace({ ...place, messageId: null })}>
            {t('breach.backToMessages')}
          </HudButton>
        }
      />
    ) : (
      <LoadingLine />
    );
  }
  return (
    <TitledPanel title={title} className="network-panel">
      <nav className="mailbox-views" aria-label={t('mailbox.views')}>
        {views.map((view) => (
          <span key={view} className="hud-glow">
            <Link
              className={`button ${place.view === view ? 'button-primary' : 'button-secondary'}`}
              aria-current={place.view === view ? 'page' : undefined}
              to={nodeSearch({ ...place, view, messagePage: 1 })}
            >
              {t(`mailbox.${view}`)}
            </Link>
          </span>
        ))}
      </nav>
      <MessageList key={`${place.view} ${place.messagePage}`} {...inbox} />
      <div className="list-panel-actions">
        <HudButton onClick={() => onPlace(placeAtNode(place, null))}>
          {t('breach.backToNodes')}
        </HudButton>
      </div>
    </TitledPanel>
  );
}

function MessageList({
  viewHrefs,
  place,
  onPlace,
  hacking,
  challengesHref,
  isLostAccess,
}: InboxProps) {
  const { t, locale } = useLocale();
  const client = useDeviceApiClient();
  const addressText = useAddressText();
  const [readings, setReadings] = useState(0);
  const { view } = place;
  const load = useBreachLoad(
    () => loadBreachMessages(client, viewHrefs[view], place.messagePage),
    readings + hacking.changes,
    isLostAccess,
  );
  if (load.state === 'loading') {
    return <LoadingLine />;
  }
  if (load.state === 'failed') {
    return <LoadFailure code={load.code} onRetry={() => setReadings((count) => count + 1)} />;
  }
  const { messages } = load.value;

  function targetOf({
    placeId,
    addresses,
    sentAtUtc,
    encryptionLevel,
  }: BreachMessage): HackedTarget {
    const more =
      addresses.length > namedRecipients ? ` +${addresses.length - namedRecipients}` : '';
    return {
      kind: 'message',
      id: placeId,
      name: `${addressText(view, addresses.slice(0, namedRecipients))}${more} · ${formatDateTime(new Date(sentAtUtc), locale)}`,
      level: encryptionLevel,
      takesPlug: true,
    };
  }

  function hack(target: HackedTarget, running: string | null) {
    hacking.play(target, running, () => onPlace({ ...place, messageId: target.id }));
  }

  /** The challenge of a message on another page, in the other view or in another inbox is not offered here. */
  function knownTarget({ kind, id }: ChallengeTarget): HackedTarget | null {
    const message = messages.find(({ placeId }) => kind === 'message' && placeId === id);
    return message === undefined ? null : targetOf(message);
  }

  return (
    <>
      {hacking.isIdle && (
        <RunningChallengeOffer
          challengesHref={challengesHref}
          nameOf={(target) => knownTarget(target)?.name ?? null}
          isLostAccess={isLostAccess}
          onContinue={({ target, href }) => {
            const known = knownTarget(target);
            if (known !== null) {
              hack(known, href);
            }
          }}
        />
      )}
      {messages.length === 0 ? (
        <p role="status">{t(emptyTexts[view])}</p>
      ) : (
        <ul className="mailbox-list hud-arrivals" aria-label={t(`mailbox.${view}`)}>
          {messages.map((message) => (
            <li key={message.placeId}>
              {message.title === null ? (
                <button
                  type="button"
                  className="mailbox-row hud-cut hud-frame hud-inset"
                  onClick={() => hack(targetOf(message), null)}
                >
                  <MessageRowContent view={view} message={message} />
                </button>
              ) : (
                <Link
                  className="mailbox-row hud-cut hud-frame hud-inset"
                  to={nodeSearch({ ...place, messageId: message.placeId })}
                >
                  <MessageRowContent view={view} message={message} />
                </Link>
              )}
            </li>
          ))}
        </ul>
      )}
      <ListPaging
        page={load.value}
        linkTo={(messagePage) => nodeSearch({ ...place, messagePage })}
      />
    </>
  );
}

function MessageRowContent({
  view,
  message: { title, addresses, sentAtUtc, isHidden, encryptionLevel },
}: {
  readonly view: MailboxView;
  readonly message: BreachMessage;
}) {
  const { t } = useLocale();
  return (
    <>
      <span className="mailbox-row-heading">
        {title === null ? (
          <MessageLock level={encryptionLevel} />
        ) : (
          <span className="mailbox-row-title">{title}</span>
        )}
        {isHidden && <span className="tree-item-mark">{t('breach.hidden')}</span>}
      </span>
      <MessageRowOrigin view={view} addresses={addresses} sentAtUtc={sentAtUtc} />
    </>
  );
}

function MessageLock({ level }: { readonly level: number | null }) {
  const { t } = useLocale();
  return level === null ? (
    <LockMark>{t('datapadReader.locked')}</LockMark>
  ) : (
    <EncryptionMark level={level} />
  );
}
