import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { useLoad } from '../api/useLoad';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import type { MessageKey } from '../i18n/messages';
import { LoadFailure } from '../networks/PlayerShell';
import {
  loadOpenNode,
  nodeSearch,
  type GoToNodePlace,
  type InboxView,
  type NodePlace,
} from './breachNode';

const viewTexts: Readonly<Record<InboxView, MessageKey>> = {
  received: 'mailbox.inbox',
  sent: 'mailbox.sent',
};

/** An inbox or a Storage that the hacker has opened (WEBFORM-16). It shows nothing of what the node holds yet. */
export function OpenBreachNode({
  nodesHref,
  nodeId,
  place,
  onPlace,
  isLostAccess,
}: {
  readonly nodesHref: string;
  readonly nodeId: string;
  readonly place: NodePlace;
  readonly onPlace: GoToNodePlace;
  readonly isLostAccess: (code: string) => boolean;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [attempt, setAttempt] = useState(0);
  const load = useLoad(() => loadOpenNode(client, nodesHref, nodeId), attempt);
  const failedCode = load.state === 'failed' ? load.code : null;
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;

  useEffect(() => {
    if (failedCode !== null) {
      isLostAccessRef.current(failedCode);
    }
  }, [failedCode]);

  const back = (
    <HudButton onClick={() => onPlace({ ...place, nodeId: null, view: 'received' })}>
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
  const { kind, label } = load.value;
  return (
    <TitledPanel
      title={`${label} (${t(`breach.${kind}`)})`}
      className="network-panel list-panel open-node"
    >
      {kind === 'inbox' && (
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
      )}
      <p role="status">{t('breach.nothingToShow')}</p>
      <div className="list-panel-actions">{back}</div>
    </TitledPanel>
  );
}
