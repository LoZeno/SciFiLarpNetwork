import { ContentDisplay } from '../content/ContentDisplay';
import { StatusMessage } from '../hud/StatusMessage';
import { formatDateTime, useLocale } from '../i18n/LocaleProvider';
import { storageMediaAddress } from '../storage/storage';
import type { NewsStory } from './newsFeed';

/** Whether a story is flagged as fake, who reported it and when, and its body. */
export function StoryText({
  story: { displayAuthor, startsAtUtc, bodyBlocks, mediaContent, isFlaggedAsFake },
}: {
  readonly story: Pick<
    NewsStory,
    'displayAuthor' | 'startsAtUtc' | 'bodyBlocks' | 'mediaContent' | 'isFlaggedAsFake'
  >;
}) {
  const { t, locale } = useLocale();
  const [sentBefore, sentAfter = ''] = t('newsFeed.sentOn').split('{0}');
  return (
    <>
      {isFlaggedAsFake && <StatusMessage kind="warning" word={t('newsFeed.flaggedAsFake')} />}
      <p className="news-story-origin">
        {displayAuthor !== null && (
          <strong>{t('newsFeed.reportedBy').replace('{0}', () => displayAuthor)}</strong>
        )}
        <span>
          {sentBefore}
          <time dateTime={startsAtUtc}>{formatDateTime(new Date(startsAtUtc), locale)}</time>
          {sentAfter}
        </span>
      </p>
      <section className="mailbox-body" aria-label={t('messages.body')}>
        <ContentDisplay blocks={bodyBlocks} mediaAddress={storageMediaAddress(mediaContent)} />
      </section>
    </>
  );
}
