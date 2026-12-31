import { useState, type ReactNode } from 'react';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { SuccessNotice } from '../hud/SuccessNotice';
import { useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';
import { HeadlineListPanel } from '../news/HeadlineListPanel';
import { loadBreach, type Breach } from './breach';
import { nodeSearch, type GoToNodePlace, type NodePlace } from './breachNode';
import { BreachNodes } from './BreachNodes';
import { BreachPlantingView } from './BreachPlantingView';
import { BreachStoryView } from './BreachStoryView';
import { DatapadForCopies } from './DatapadForCopies';
import type { NodeHacking } from './NodeChallenge';
import { OpenBreachNode } from './OpenBreachNode';
import { useBreachLoad } from './useBreachLoad';
import { useBreachNews } from './useBreachNews';
import { useShowsPlanted } from './useShowsPlanted';

/** What a place of the breached network works with. */
export interface BreachedPlaceProps {
  readonly challengesHref: string;
  /** Closes the page when a request says that the connection is over. */
  readonly isLostAccess: (code: string) => boolean;
}

export type BreachedPlaces = (props: BreachedPlaceProps) => ReactNode;

/**
 * What a hacker finds inside a breached network (SPEC-68), or one story of its news (WEBFORM-14), or
 * the place where they plant one (SPEC-56), or one inbox or Storage they have opened there (WEBFORM-16).
 */
export function BreachedNetworkPage({
  breachHref,
  nodePlace,
  onNodePlace,
  hacking,
  places,
  ...place
}: BreachedPlaceProps & {
  readonly breachHref: string;
  readonly nodePlace: NodePlace;
  readonly onNodePlace: GoToNodePlace;
  readonly hacking: NodeHacking;
  readonly places?: BreachedPlaces;
}) {
  const client = useDeviceApiClient();
  const [attempt, setAttempt] = useState(0);
  const load = useBreachLoad(() => loadBreach(client, breachHref), attempt, place.isLostAccess);
  /** The breach since the hacker chose a datapad on this page. */
  const [changed, setChanged] = useState<Breach | null>(null);

  if (load.state === 'loading') {
    return <LoadingLine />;
  }
  if (load.state === 'failed') {
    return <LoadFailure code={load.code} onRetry={() => setAttempt((count) => count + 1)} />;
  }
  const breach = changed ?? load.value;
  if (nodePlace.storyId !== null) {
    return (
      <BreachStoryView
        newsHref={breach.newsHref}
        storyId={nodePlace.storyId}
        place={nodePlace}
        onPlace={onNodePlace}
        hacking={hacking}
        {...place}
      />
    );
  }
  if (nodePlace.isPlanting) {
    return (
      <BreachPlantingView
        newsHref={breach.newsHref}
        place={nodePlace}
        onPlace={onNodePlace}
        hacking={hacking}
        {...place}
      />
    );
  }
  return (
    <div className="hud-stack">
      {nodePlace.nodeId === null ? (
        <>
          <News
            href={breach.newsHref}
            place={nodePlace}
            onPlace={onNodePlace}
            isLostAccess={place.isLostAccess}
          />
          <BreachNodes
            href={breach.nodesHref}
            place={nodePlace}
            onPlace={onNodePlace}
            hacking={hacking}
            {...place}
          />
          {places?.(place)}
        </>
      ) : (
        <OpenBreachNode
          nodesHref={breach.nodesHref}
          nodeId={nodePlace.nodeId}
          place={nodePlace}
          onPlace={onNodePlace}
          hacking={hacking}
          datapadName={breach.datapadName}
          {...place}
        />
      )}
      <DatapadForCopies breach={breach} isLostAccess={place.isLostAccess} onChosen={setChanged} />
    </div>
  );
}

/** The active stories, newest start first (WEBFORM-14). */
function News({
  href,
  place,
  onPlace,
  isLostAccess,
}: {
  readonly href: string;
  readonly place: NodePlace;
  readonly onPlace: GoToNodePlace;
  readonly isLostAccess: (code: string) => boolean;
}) {
  const { t } = useLocale();
  const { news, failure, readAgain } = useBreachNews(href, isLostAccess);
  const [showsPlanted, setShowsPlanted] = useShowsPlanted();
  return (
    <HeadlineListPanel
      feed={news}
      failure={failure}
      onRetry={readAgain}
      className="network-panel"
      searchOf={(storyId) => nodeSearch({ ...place, storyId })}
    >
      {showsPlanted && (
        <SuccessNotice onClose={() => setShowsPlanted(false)}>
          <p>{t('breach.storyPlanted')}</p>
        </SuccessNotice>
      )}
      {news !== null && news.plantingHref !== null && (
        <div className="form-buttons">
          <HudButton onClick={() => onPlace({ ...place, isPlanting: true })}>
            {t('breach.plantStory')}
          </HudButton>
        </div>
      )}
    </HeadlineListPanel>
  );
}
