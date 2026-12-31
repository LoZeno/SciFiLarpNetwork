import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { LoadingLine } from '../hud/Crt';
import { TitledPanel } from '../hud/TitledPanel';
import { formatDateTime, useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';
import type { Headline } from './newsFeed';

/** A story in a list; one without `isRead` is in a list that does not mark what is read. */
type ListedHeadline = Omit<Headline, 'isRead' | 'version'> & { readonly isRead?: boolean };

/** The address, after the page's own path, of the feed with a story open, or of the headlines alone. */
export function storySearch(storyId: string | null): string {
  return storyId === null ? '' : `?${new URLSearchParams({ story: storyId }).toString()}`;
}

/** The headlines, newest start first. A failed read keeps the ones last read in view. */
export function HeadlineListPanel({
  feed,
  failure,
  onRetry,
  className = 'mailbox-panel list-panel',
  searchOf = storySearch,
  children,
}: {
  readonly feed: { readonly headlines: readonly ListedHeadline[] } | null;
  readonly failure: string | null;
  readonly onRetry: () => void;
  readonly className?: string;
  /** The address, after the page's own path, that opens a story. */
  readonly searchOf?: (storyId: string) => string;
  /** What the page offers below the headlines. */
  readonly children?: ReactNode;
}) {
  const { t } = useLocale();
  return (
    <TitledPanel title={t('newsFeed.title')} className={className}>
      {failure !== null && <LoadFailure code={failure} onRetry={onRetry} />}
      {failure === null && feed === null && <LoadingLine />}
      {feed?.headlines.length === 0 && <p role="status">{t('newsFeed.empty')}</p>}
      {feed !== null && feed.headlines.length > 0 && (
        <ul className="mailbox-list hud-arrivals" aria-label={t('newsFeed.headlines')}>
          {feed.headlines.map((headline) => (
            <li key={headline.storyId}>
              <HeadlineRow headline={headline} search={searchOf(headline.storyId)} />
            </li>
          ))}
        </ul>
      )}
      {children}
    </TitledPanel>
  );
}

function HeadlineRow({
  headline,
  search,
}: {
  readonly headline: ListedHeadline;
  readonly search: string;
}) {
  const { t, locale } = useLocale();
  const isUnread = headline.isRead === false;
  return (
    <Link
      className={`mailbox-row hud-cut hud-frame hud-inset${isUnread ? ' mailbox-row-unread' : ''}`}
      to={{ search }}
    >
      <span className="mailbox-row-heading">
        {isUnread && <span className="mailbox-unread-mark">{t('mailbox.unread')}</span>}
        <span className="mailbox-row-title">{headline.title}</span>
      </span>
      {headline.isFlaggedAsFake && (
        <span className="news-fake-mark">{t('newsFeed.flaggedAsFake')}</span>
      )}
      <span className="mailbox-row-details">
        <span className="mailbox-row-address">{headline.displayAuthor}</span>
        <time dateTime={headline.startsAtUtc}>
          {formatDateTime(new Date(headline.startsAtUtc), locale)}
        </time>
      </span>
    </Link>
  );
}
