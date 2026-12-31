import { useEffect, useRef, useState } from 'react';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { RunningChallengeOffer } from '../hacking/RunningChallengeOffer';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { usePageRequests } from '../mailbox/mailboxRequests';
import { LoadFailure } from '../networks/PlayerShell';
import type { BreachedPlaceProps } from './BreachedNetworkPage';
import { BreachLock } from './BreachLock';
import { closeStoryRequest } from './breachNews';
import type { GoToNodePlace, NodePlace } from './breachNode';
import { loadPlanting, plantingTargetKind } from './breachPlanting';
import type { NodeHacking } from './NodeChallenge';
import { PlantedStoryForm } from './PlantedStoryForm';
import { useBreachLoad } from './useBreachLoad';
import { useShowsPlanted } from './useShowsPlanted';

/**
 * Where a hacker plants a story (SPEC-56): first the challenge of the network's news service, and then the editor. It
 * goes back to the news once the story is online.
 */
export function BreachPlantingView({
  newsHref,
  place,
  onPlace,
  hacking,
  challengesHref,
  isLostAccess,
}: BreachedPlaceProps & {
  readonly newsHref: string;
  readonly place: NodePlace;
  readonly onPlace: GoToNodePlace;
  readonly hacking: NodeHacking;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [readings, setReadings] = useState(0);
  const [isDone, setIsDone] = useState(false);
  const [, setShowsPlanted] = useShowsPlanted();
  const { requests, close } = usePageRequests(client, closeStoryRequest);
  const load = useBreachLoad(
    () => loadPlanting(client, newsHref),
    readings + hacking.changes,
    isLostAccess,
  );
  const goBack = () => onPlace({ ...place, isPlanting: false }, { replace: true });
  const goBackRef = useRef(goBack);
  goBackRef.current = goBack;

  // Only once the form has let go of its text, or going back would ask whether to save it.
  useEffect(() => {
    if (isDone) {
      goBackRef.current();
    }
  }, [isDone]);

  if (load.state === 'loading') {
    return <LoadingLine />;
  }
  const back = <HudButton onClick={goBack}>{t('breach.backToNews')}</HudButton>;
  if (load.state === 'failed') {
    return (
      <LoadFailure code={load.code} onRetry={() => setReadings((count) => count + 1)}>
        {back}
      </LoadFailure>
    );
  }

  const planting = load.value;
  if (planting.actions !== null) {
    close.current = planting.actions.close;
    return (
      <PlantedStoryForm
        planting={planting}
        actions={planting.actions}
        requests={requests}
        isLostAccess={isLostAccess}
        onPlanted={() => {
          setShowsPlanted(true);
          setIsDone(true);
        }}
        onCancel={() => setIsDone(true)}
      />
    );
  }

  const { targetId, level } = planting;
  const newsService = t('breach.newsService');

  function hack(running: string | null) {
    hacking.play(
      { kind: plantingTargetKind, id: targetId, name: newsService, level, takesPlug: false },
      running,
      () => undefined, // The panel that goes counts as a change, which reads the planting again.
    );
  }

  return (
    <TitledPanel title={t('breach.plantStory')} className="network-panel">
      {hacking.isIdle && (
        <RunningChallengeOffer
          challengesHref={challengesHref}
          nameOf={({ kind, id }) =>
            kind === plantingTargetKind && id === targetId ? newsService : null
          }
          isLostAccess={isLostAccess}
          onContinue={({ href }) => hack(href)}
        />
      )}
      <p>{t('breach.plantingProtected')}</p>
      <div className="form-buttons">
        <HudButton variant="main" onClick={() => hack(null)}>
          {t('hacking.startChallenge')}
        </HudButton>
        <BreachLock level={level} />
      </div>
      <div className="form-buttons">{back}</div>
    </TitledPanel>
  );
}
