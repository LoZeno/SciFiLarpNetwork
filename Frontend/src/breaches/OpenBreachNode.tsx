import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import type { MessageKey } from '../i18n/messages';
import { LoadFailure } from '../networks/PlayerShell';
import type { BreachedPlaceProps } from './BreachedNetworkPage';
import {
  loadOpenNode,
  nodeSearch,
  type GoToNodePlace,
  type InboxView,
  type NodePlace,
} from './breachNode';
import { BreachStorage } from './BreachStorage';
import type { NodeHacking } from './NodeChallenge';
import { useBreachLoad } from './useBreachLoad';

const viewTexts: Readonly<Record<InboxView, MessageKey>> = {
  received: 'mailbox.inbox',
  sent: 'mailbox.sent',
};

/** An inbox or a Storage that the hacker has opened (WEBFORM-16). An inbox shows nothing of what it holds yet. */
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
    <HudButton onClick={() => onPlace({ ...place, nodeId: null, view: 'received', fileId: null })}>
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
  const { kind, label, filesHref } = load.value;
  const title = `${label} (${t(`breach.${kind}`)})`;
  if (filesHref !== null) {
    return (
      <BreachStorage
        filesHref={filesHref}
        title={title}
        place={place}
        onPlace={onPlace}
        hacking={hacking}
        datapadName={datapadName}
        challengesHref={challengesHref}
        isLostAccess={isLostAccess}
      />
    );
  }
  return (
    <TitledPanel title={title} className="network-panel">
      <nav className="mailbox-views" aria-label={t('mailbox.views')}>
        {(['received', 'sent'] as const).map((view) => (
          <span key={view} className="hud-glow">
            <Link
              className={`button ${place.view === view ? 'button-primary' : 'button-secondary'}`}
              aria-current={place.view === view ? 'page' : undefined}
              to={nodeSearch({ ...place, view })}
            >
              {t(viewTexts[view])}
            </Link>
          </span>
        ))}
      </nav>
      <p role="status">{t('breach.nothingToShow')}</p>
      <div className="list-panel-actions">{back}</div>
    </TitledPanel>
  );
}
