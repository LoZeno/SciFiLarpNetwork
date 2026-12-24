import { Link } from 'react-router-dom';
import { LoadingLine } from '../hud/Crt';
import { TitledPanel } from '../hud/TitledPanel';
import { formatDateTime, useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';
import type { Headline, NewsFeed } from './newsFeed';

/** The address, after the page's own path, of the feed with a story open, or of the headlines alone. */
export function storySearch(storyId: string | null): string {
  return storyId === null ? '' : `?${new URLSearchParams({ story: storyId }).toString()}`;
}

/** The headlines, newest start first. A failed read keeps the ones last read in view. */
export function HeadlineListPanel({
  feed,
  failure,
  onRetry,
}: {
  readonly feed: NewsFeed | null;
  readonly failure: string | null;
  readonly onRetry: () => void;
}) {
  const { t } = useLocale();
  return (
    <TitledPanel title={t('newsFeed.title')} className="mailbox-panel list-panel">
      {failure !== null && <LoadFailure code={failure} onRetry={onRetry} />}
      {failure === null && feed === null && <LoadingLine />}
      {feed?.headlines.length === 0 && <p role="status">{t('newsFeed.empty')}</p>}
      {feed !== null && feed.headlines.length > 0 && (
        <ul className="mailbox-list hud-arrivals" aria-label={t('newsFeed.headlines')}>
          {feed.headlines.map((headline) => (
            <li key={headline.storyId}>
              <HeadlineRow headline={headline} />
            </li>
          ))}
        </ul>
      )}
    </TitledPanel>
  );
}

function HeadlineRow({ headline }: { readonly headline: Headline }) {
  const { t, locale } = useLocale();
  return (
    <Link
      className={`mailbox-row hud-cut hud-frame hud-inset${headline.isRead ? '' : ' mailbox-row-unread'}`}
      to={{ search: storySearch(headline.storyId) }}
    >
      <span className="mailbox-row-heading">
        {!headline.isRead && <span className="mailbox-unread-mark">{t('mailbox.unread')}</span>}
        <span className="mailbox-row-title">{headline.title}</span>
      </span>
      <span className="mailbox-row-details">
        <span className="mailbox-row-address">{headline.displayAuthor}</span>
        <time dateTime={headline.startsAtUtc}>
          {formatDateTime(new Date(headline.startsAtUtc), locale)}
        </time>
      </span>
    </Link>
  );
}
