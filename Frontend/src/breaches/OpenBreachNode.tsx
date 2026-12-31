import { useState } from 'react';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';
import type { BreachedPlaceProps } from './BreachedNetworkPage';
import { BreachInbox } from './BreachInbox';
import {
  loadOpenNode,
  nodeHref,
  placeAtNode,
  type GoToNodePlace,
  type NodePlace,
} from './breachNode';
import { BreachStorage } from './BreachStorage';
import type { NodeHacking } from './NodeChallenge';
import { useBreachLoad } from './useBreachLoad';

/** An inbox or a Storage that the hacker has opened (WEBFORM-16). */
export function OpenBreachNode({
  nodesHref,
  nodeId,
  place,
  onPlace,
  hacking,
  datapadName,
  challengesHref,
  isLostAccess,
}: BreachedPlaceProps & {
  readonly nodesHref: string;
  readonly nodeId: string;
  readonly place: NodePlace;
  readonly onPlace: GoToNodePlace;
  readonly hacking: NodeHacking;
  /** The datapad that takes the copies; `null` until one is chosen. */
  readonly datapadName: string | null;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [attempt, setAttempt] = useState(0);
  const load = useBreachLoad(() => loadOpenNode(client, nodesHref, nodeId), attempt, isLostAccess);

  const back = (
    <HudButton onClick={() => onPlace(placeAtNode(place, null))}>
      {t('breach.backToNodes')}
    </HudButton>
  );
  if (load.state === 'loading') {
    return <LoadingLine />;
  }
  if (load.state === 'failed') {
    return (
      <LoadFailure code={load.code} onRetry={() => setAttempt((count) => count + 1)}>
        {back}
      </LoadFailure>
    );
  }
  const { kind, label, filesHref, messageHrefs } = load.value;
  const opened = {
    title: `${label} (${t(`breach.${kind}`)})`,
    place,
    onPlace,
    hacking,
    datapadName,
    challengesHref,
    isLostAccess,
  };
  if (messageHrefs !== null) {
    return (
      <BreachInbox inboxHref={nodeHref(nodesHref, nodeId)} viewHrefs={messageHrefs} {...opened} />
    );
  }
  return filesHref === null ? (
    <LoadFailure code="errors.requestFailed" onRetry={() => setAttempt((count) => count + 1)}>
      {back}
    </LoadFailure>
  ) : (
    <BreachStorage filesHref={filesHref} {...opened} />
  );
}
