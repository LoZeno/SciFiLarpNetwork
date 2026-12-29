import { useEffect, useRef, useState, type ReactNode } from 'react';
import { useLoad } from '../api/useLoad';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine } from '../hud/Crt';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import type { MessageKey } from '../i18n/messages';
import { LoadFailure } from '../networks/PlayerShell';
import { loadBreach } from './breach';
import { DatapadForCopies } from './DatapadForCopies';

/** What a place of the breached network works with. */
export interface BreachedPlaceProps {
  readonly challengesHref: string;
  /** Closes the page when a request says that the connection is over. */
  readonly isLostAccess: (code: string) => boolean;
}

export type BreachedPlaces = (props: BreachedPlaceProps) => ReactNode;

/** What a hacker finds inside a breached network (SPEC-68). */
export function BreachedNetworkPage({
  breachHref,
  places,
  ...place
}: BreachedPlaceProps & {
  readonly breachHref: string;
  readonly places?: BreachedPlaces;
}) {
  const client = useDeviceApiClient();
  const [attempt, setAttempt] = useState(0);
  const load = useLoad(() => loadBreach(client, breachHref), attempt);
  const failedCode = load.state === 'failed' ? load.code : null;
  const isLostAccessRef = useRef(place.isLostAccess);
  isLostAccessRef.current = place.isLostAccess;

  useEffect(() => {
    if (failedCode !== null) {
      isLostAccessRef.current(failedCode);
    }
  }, [failedCode]);

  if (load.state === 'loading') {
    return <LoadingLine />;
  }
  if (load.state === 'failed') {
    return <LoadFailure code={load.code} onRetry={() => setAttempt((count) => count + 1)} />;
  }
  return (
    <div className="hud-stack">
      <EmptyPlace title="breach.news" />
      <EmptyPlace title="breach.nodes" />
      {places?.(place)}
      <DatapadForCopies firstBreach={load.value} isLostAccess={place.isLostAccess} />
    </div>
  );
}

function EmptyPlace({ title }: { readonly title: MessageKey }) {
  const { t } = useLocale();
  return (
    <TitledPanel title={t(title)} className="network-panel">
      <p>{t('breach.nothingYet')}</p>
    </TitledPanel>
  );
}
