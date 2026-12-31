import { useEffect, useState } from 'react';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { EncryptionMark } from '../encryption/EncryptionMark';
import type { HackedTarget } from '../hacking/HackingChallengeLayer';
import { RunningChallengeOffer } from '../hacking/RunningChallengeOffer';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { LockMark } from '../hud/LockMark';
import { StatusMessage } from '../hud/StatusMessage';
import { SuccessNotice } from '../hud/SuccessNotice';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { usePageRequests } from '../mailbox/mailboxRequests';
import { LoadFailure } from '../networks/PlayerShell';
import { neighboursOf, storyHref } from '../news/newsFeed';
import { StoryText } from '../news/StoryText';
import type { BreachedPlaceProps } from './BreachedNetworkPage';
import { closeStoryRequest, loadBreachStory, type BreachStory } from './breachNews';
import type { GoToNodePlace, NodePlace } from './breachNode';
import { BreachStoryForm } from './BreachStoryForm';
import type { NodeHacking } from './NodeChallenge';
import { useBreachLoad } from './useBreachLoad';
import { useBreachNews } from './useBreachNews';

const targetKind = 'newsStory';

/**
 * One story of a breached network, with the way to the ones beside it (WEBFORM-14). Reading it marks nothing as read.
 * **Change story** starts its challenge, and opens the editor once the story is open to the hacker, on the text saved
 * last. The story is read again when the news lists a newer version.
 */
export function BreachStoryView({
  newsHref,
  storyId,
  place,
  onPlace,
  hacking,
  challengesHref,
  isLostAccess,
}: BreachedPlaceProps & {
  readonly newsHref: string;
  readonly storyId: string;
  readonly place: NodePlace;
  readonly onPlace: GoToNodePlace;
  readonly hacking: NodeHacking;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const { news, readAgain: readNewsAgain } = useBreachNews(newsHref, isLostAccess);
  const [readings, setReadings] = useState(0);
  const [isEditing, setIsEditing] = useState(false);
  const [showsSaved, setShowsSaved] = useState(false);
  const { requests, close } = usePageRequests(client, closeStoryRequest);
  const load = useBreachLoad(
    () => loadBreachStory(client, storyHref(newsHref, storyId)),
    readings + hacking.changes,
    isLostAccess,
  );
  const readAgain = () => setReadings((count) => count + 1);
  const headlines = news?.headlines ?? [];
  const listed = headlines.find((headline) => headline.storyId === storyId);
  const isOutdated =
    !isEditing &&
    load.state === 'loaded' &&
    listed !== undefined &&
    listed.version > load.value.version;

  useEffect(() => {
    if (isOutdated) {
      setReadings((count) => count + 1);
    }
  }, [isOutdated]);

  const back = (
    <HudButton onClick={() => onPlace({ ...place, storyId: null })}>
      {t('breach.backToNews')}
    </HudButton>
  );

  if (load.state === 'loading') {
    return <LoadingLine />;
  }
  if (load.state === 'failed') {
    return (
      <LoadFailure code={load.code} onRetry={readAgain}>
        {back}
      </LoadFailure>
    );
  }

  const story = load.value;
  const { editing } = story;
  if (editing !== null) {
    close.current = editing.close;
    if (isEditing) {
      return (
        <BreachStoryForm
          story={story}
          editing={editing}
          requests={requests}
          isLostAccess={isLostAccess}
          onSaved={() => {
            setIsEditing(false);
            setShowsSaved(true);
            readAgain();
            readNewsAgain();
          }}
          onCancel={(hasTriedToSave) => {
            setIsEditing(false);
            if (hasTriedToSave) {
              readAgain();
            }
          }}
          onReload={readAgain}
        />
      );
    }
  }

  const { newer, older } = neighboursOf(headlines, story);
  const hasEnded = news !== null && listed === undefined;

  function hack(running: string | null) {
    hacking.play(targetOf(story), running, () => setIsEditing(true));
  }

  function change() {
    setShowsSaved(false);
    if (editing === null) {
      hack(null);
    } else {
      setIsEditing(true);
      readAgain();
    }
  }

  function goTo(next: string | undefined) {
    if (next !== undefined) {
      onPlace({ ...place, storyId: next }, { replace: true });
    }
  }

  return (
    <TitledPanel title={story.title} className="network-panel">
      {showsSaved && (
        <SuccessNotice onClose={() => setShowsSaved(false)}>
          <p>{t('breach.storyChanged')}</p>
        </SuccessNotice>
      )}
      {hacking.isIdle && editing === null && (
        <RunningChallengeOffer
          challengesHref={challengesHref}
          nameOf={({ kind, id }) => (kind === targetKind && id === storyId ? story.title : null)}
          isLostAccess={isLostAccess}
          onContinue={({ href }) => hack(href)}
        />
      )}
      {hasEnded && (
        <StatusMessage kind="warning" word={t('newsFeed.ended')}>
          <p>{t('newsFeed.endedDetails')}</p>
        </StatusMessage>
      )}
      <StoryText story={story} />
      {!hasEnded && (
        <div className="form-buttons">
          <HudButton variant="main" onClick={change}>
            {t('breach.changeStory')}
          </HudButton>
          {editing === null && <StoryLock level={story.level} />}
        </div>
      )}
      <div className="form-buttons">
        <HudButton disabled={newer === null} onClick={() => goTo(newer?.storyId)}>
          {t('newsFeed.previous')}
        </HudButton>
        <HudButton disabled={older === null} onClick={() => goTo(older?.storyId)}>
          {t('newsFeed.next')}
        </HudButton>
        {back}
      </div>
    </TitledPanel>
  );
}

function targetOf({ storyId, title, level }: BreachStory): HackedTarget {
  return { kind: targetKind, id: storyId, name: title, level, takesPlug: false };
}

function StoryLock({ level }: { readonly level: number | null }) {
  const { t } = useLocale();
  return level === null ? (
    <LockMark>{t('datapadReader.locked')}</LockMark>
  ) : (
    <EncryptionMark level={level} />
  );
}
