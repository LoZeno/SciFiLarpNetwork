import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import type { Load } from '../api/useLoad';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { SuccessNotice } from '../hud/SuccessNotice';
import { TitledPanel } from '../hud/TitledPanel';
import { formatDateTime, formatNumber, useLocale } from '../i18n/LocaleProvider';
import type { Locale, MessageKey } from '../i18n/messages';
import { LoadFailure } from '../networks/PlayerShell';
import type { MailboxView, MessagePage, MessageSummary } from './mailbox';
import type { ShownNotice } from './mailboxNotice';

/** Where the player is in the mailbox, as the page's address keeps it. */
export interface MailboxPlace {
  readonly view: MailboxView;
  readonly pageNumber: number;
  readonly messageId: string | null;
}

/** The address, after the page's own path, of a place in the mailbox. */
export function placeSearch({ view, pageNumber, messageId }: MailboxPlace): string {
  const search = new URLSearchParams({ view, page: String(pageNumber) });
  if (messageId !== null) {
    search.set('message', messageId);
  }
  return `?${search.toString()}`;
}

const emptyTexts: Readonly<Record<MailboxView, MessageKey>> = {
  inbox: 'mailbox.emptyInbox',
  sent: 'mailbox.emptySent',
};

/**
 * The Inbox or the Sent view, newest first, one page at a time. `notice` says what the player has just done, and
 * `children` come below the list, such as the error of a mailbox that can no longer be read.
 */
export function MailboxListPanel({
  place,
  unreadCount,
  page,
  shown,
  notice,
  onNoticeClosed,
  hasDraft,
  onRetry,
  onWrite,
  children,
}: {
  readonly place: MailboxPlace;
  readonly unreadCount: number;
  readonly page: Load<MessagePage>;
  /** The page to show, which stays while the same page is read again after a change. */
  readonly shown: MessagePage | null;
  readonly notice: ShownNotice | null;
  readonly onNoticeClosed: () => void;
  readonly hasDraft: boolean;
  readonly onRetry: () => void;
  readonly onWrite: () => void;
  readonly children?: ReactNode;
}) {
  const { t, locale } = useLocale();
  const inboxLabel =
    unreadCount === 0
      ? t('mailbox.inbox')
      : t('mailbox.inboxUnread').replace('{0}', formatNumber(unreadCount, locale));
  return (
    <TitledPanel title={t('mailbox.title')} className="mailbox-panel list-panel">
      <nav className="mailbox-views" aria-label={t('mailbox.views')}>
        <ViewLink place={place} view="inbox">
          {inboxLabel}
        </ViewLink>
        <ViewLink place={place} view="sent">
          {t('mailbox.sent')}
        </ViewLink>
      </nav>
      {notice !== null && (
        <SuccessNotice key={notice.id} onClose={onNoticeClosed}>
          <p>{t(notice.text)}</p>
        </SuccessNotice>
      )}
      {children}
      {page.state === 'failed' && <LoadFailure code={page.code} onRetry={onRetry} />}
      {page.state !== 'failed' && shown === null && <LoadingLine />}
      {page.state !== 'failed' && shown !== null && (
        <>
          {shown.messages.length === 0 ? (
            <p role="status">{t(emptyTexts[place.view])}</p>
          ) : (
            <ul className="mailbox-list hud-arrivals" aria-label={t(`mailbox.${place.view}`)}>
              {shown.messages.map((message) => (
                <li key={message.messageId}>
                  <MessageRow place={place} message={message} locale={locale} />
                </li>
              ))}
            </ul>
          )}
          <Paging place={place} page={shown} />
        </>
      )}
      <div className="list-panel-actions">
        <HudButton variant="main" onClick={onWrite}>
          {t(hasDraft ? 'mailbox.continueDraft' : 'mailbox.write')}
        </HudButton>
      </div>
    </TitledPanel>
  );
}

function ViewLink({
  place,
  view,
  children,
}: {
  readonly place: MailboxPlace;
  readonly view: MailboxView;
  readonly children: ReactNode;
}) {
  const isShown = place.view === view;
  return (
    <span className="hud-glow">
      <Link
        className={`button ${isShown ? 'button-primary' : 'button-secondary'}`}
        aria-current={isShown ? 'page' : undefined}
        to={placeSearch({ view, pageNumber: 1, messageId: null })}
      >
        {children}
      </Link>
    </span>
  );
}

function MessageRow({
  place,
  message,
  locale,
}: {
  readonly place: MailboxPlace;
  readonly message: MessageSummary;
  readonly locale: Locale;
}) {
  const { t } = useLocale();
  const isUnread = message.view === 'inbox' && !message.isRead;
  return (
    <Link
      className={`mailbox-row hud-cut hud-frame hud-inset${isUnread ? ' mailbox-row-unread' : ''}`}
      to={placeSearch({ ...place, messageId: message.messageId })}
    >
      <span className="mailbox-row-heading">
        {isUnread && <span className="mailbox-unread-mark">{t('mailbox.unread')}</span>}
        <span className="mailbox-row-title">{message.title}</span>
      </span>
      <span className="mailbox-row-details">
        <span className="mailbox-row-address">
          {message.view === 'inbox'
            ? t('messages.from').replace('{0}', message.senderAddress)
            : t('mailbox.to').replace('{0}', message.recipientAddresses.join(', '))}
        </span>
        <time dateTime={message.sentAtUtc}>
          {formatDateTime(new Date(message.sentAtUtc), locale)}
        </time>
      </span>
    </Link>
  );
}

function Paging({ place, page }: { readonly place: MailboxPlace; readonly page: MessagePage }) {
  const { t, locale } = useLocale();
  if (page.pageCount <= 1 && !page.hasPrevious) {
    return null;
  }
  return (
    <nav className="mailbox-paging" aria-label={t('mailbox.paging')}>
      {page.hasPrevious && (
        <span className="hud-glow">
          <Link
            className="button button-secondary"
            to={placeSearch({ ...place, pageNumber: page.pageNumber - 1, messageId: null })}
          >
            {t('mailbox.previousPage')}
          </Link>
        </span>
      )}
      <span>
        {t('mailbox.pageOf')
          .replace('{0}', formatNumber(page.pageNumber, locale))
          .replace('{1}', formatNumber(page.pageCount, locale))}
      </span>
      {page.hasNext && (
        <span className="hud-glow">
          <Link
            className="button button-secondary"
            to={placeSearch({ ...place, pageNumber: page.pageNumber + 1, messageId: null })}
          >
            {t('mailbox.nextPage')}
          </Link>
        </span>
      )}
    </nav>
  );
}
