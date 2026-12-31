import { useEffect, useRef } from 'react';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine } from '../hud/Crt';
import { focusHeading } from '../hud/focusPanel';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';
import { neighboursOf, notFoundCode, storyHref, type NewsFeed } from './newsFeed';
import { StoryFlagging } from './StoryFlagging';
import { StoryText } from './StoryText';
import { useNewsStory } from './useNewsStory';

/**
 * One story in a panel in front of the headlines, with the way to the ones beside it. A story that ends while it is
 * open stays readable until the player closes it or goes to another.
 */
export function NewsStoryView({
  feedHref,
  feed,
  storyId,
  isLostAccess,
  onRead,
  onOpen,
  onClose,
}: {
  readonly feedHref: string;
  readonly feed: NewsFeed;
  readonly storyId: string;
  readonly isLostAccess: (code: string) => boolean;
  readonly onRead: () => void;
  readonly onOpen: (storyId: string) => void;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const headline = feed.headlines.find((listed) => listed.storyId === storyId);
  const { story, failure, retry } = useNewsStory(
    client,
    storyHref(feedHref, storyId),
    headline,
    isLostAccess,
    onRead,
  );
  const known = headline ?? story;
  const { newer, older } =
    known === null ? { newer: null, older: null } : neighboursOf(feed.headlines, known);
  const box = useRef<HTMLDivElement>(null);
  const focused = useRef(storyId);
  const flaggedHere = useRef(false);
  const isFlagged = story?.isFlaggedAsFake === true;

  useEffect(() => {
    // The panel in front takes the focus itself when it opens; going to another story replaces what had it.
    if (focused.current !== storyId && box.current !== null) {
      focused.current = storyId;
      focusHeading(box.current);
    }
  }, [storyId]);

  useEffect(() => {
    // The button that had the focus goes away with the flag.
    if (!isFlagged) {
      return undefined;
    }
    if (flaggedHere.current && box.current !== null) {
      focusHeading(box.current);
    }
    return () => {
      flaggedHere.current = false;
    };
  }, [isFlagged]);

  return (
    <div className="front-panel" ref={box}>
      <TitledPanel
        key={storyId}
        title={story?.title ?? headline?.title ?? t('newsFeed.title')}
        className="mailbox-panel"
      >
        {story !== null && headline === undefined && (
          <StatusMessage kind="warning" word={t('newsFeed.ended')}>
            <p>{t('newsFeed.endedDetails')}</p>
          </StatusMessage>
        )}
        {story !== null && <StoryText story={story} />}
        {story !== null && (
          <StoryFlagging
            action={headline === undefined ? null : story.flagAsFake}
            title={story.title}
            isLostAccess={isLostAccess}
            onFlagged={() => {
              flaggedHere.current = true;
              retry();
              onRead();
            }}
          />
        )}
        {story === null && failure === null && <LoadingLine />}
        {failure === notFoundCode && <p role="status">{t('newsFeed.notInTheNews')}</p>}
        {failure !== null && failure !== notFoundCode && (
          <LoadFailure code={failure} onRetry={retry} />
        )}
        <div className="form-buttons">
          <HudButton
            disabled={newer === null}
            onClick={() => newer !== null && onOpen(newer.storyId)}
          >
            {t('newsFeed.previous')}
          </HudButton>
          <HudButton
            disabled={older === null}
            onClick={() => older !== null && onOpen(older.storyId)}
          >
            {t('newsFeed.next')}
          </HudButton>
          <HudButton onClick={onClose}>{t('common.close')}</HudButton>
        </div>
      </TitledPanel>
    </div>
  );
}
