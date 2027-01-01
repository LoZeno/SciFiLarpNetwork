import { useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { findAction } from '../networks/characterSession';
import { networkSignInPath, type DeviceNetwork } from '../networks/deviceNetworks';
import { NetworkScreen } from '../networks/NetworkScreen';
import { OpenNetworkPage, type OpenedNetwork } from '../networks/OpenNetworkPage';
import { SignInWays } from '../networks/SignInWays';
import type { BreachedPlaces } from './BreachedNetworkPage';
import { HackedNetwork } from './HackedNetwork';
import {
  findHackingSession,
  hackingAccessActionName,
  readHackingSession,
  type HackingSession,
} from './hackingSession';

type Visit =
  /** Nobody has said who they are, or nothing is known yet. */
  | { readonly state: 'unknown' }
  | {
      readonly state: 'hacking';
      readonly network: DeviceNetwork;
      readonly session: HackingSession;
    }
  | { readonly state: 'closed'; readonly network: DeviceNetwork };

/**
 * The hacking access of a network's sign-in screen (SPEC-68): a hacker says who they are, wins the network's challenge,
 * and is inside. A reload goes on with the hacking session of this device.
 * @param places More places of the breached network; stories and tests set it to show made-up ones.
 */
export function HackingAccessPage({ places }: { readonly places?: BreachedPlaces }) {
  const client = useDeviceApiClient();
  const [visit, setVisit] = useState<Visit>({ state: 'unknown' });
  const [, setSearch] = useSearchParams();

  if (visit.state === 'hacking') {
    const { network, session } = visit;
    return (
      <HackedNetwork
        network={network}
        firstSession={session}
        exitPath={networkSignInPath(network.code)}
        {...(places === undefined ? {} : { places })}
        onClosed={() => setVisit({ state: 'closed', network })}
      />
    );
  }

  if (visit.state === 'closed') {
    return <ClosedConnection network={visit.network} />;
  }

  return (
    <OpenNetworkPage
      goOn={async (entity, network) => {
        const session = await findHackingSession(client, entity, network.networkId);
        if (session !== null) {
          setVisit({ state: 'hacking', network, session });
        }
        return session !== null;
      }}
    >
      {(opened) => (
        <IdentificationPanel
          {...opened}
          onIdentified={(session) => {
            // A page left open from an earlier breach may name a node, which is closed in this one.
            setSearch({}, { replace: true });
            setVisit({ state: 'hacking', network: opened.network, session });
          }}
        />
      )}
    </OpenNetworkPage>
  );
}

function IdentificationPanel({
  network,
  entity,
  onIdentified,
}: OpenedNetwork & { readonly onIdentified: (session: HackingSession) => void }) {
  const { t } = useLocale();
  return (
    <TitledPanel title={t('networkSignIn.hackingAccess')} className="network-panel">
      <SignInWays
        action={findAction(entity, hackingAccessActionName)}
        submitLabel={t('breach.connect')}
        onAccepted={(answer) => onIdentified(readHackingSession(answer))}
      />
      <BackToSignIn network={network} />
    </TitledPanel>
  );
}

/**
 * It does not open the sign-in screen by itself, because that would sign out a character who signed in on this device
 * meanwhile, in another tab.
 */
function ClosedConnection({ network }: { readonly network: DeviceNetwork }) {
  const { t } = useLocale();
  return (
    <NetworkScreen network={network}>
      <StatusMessage kind="warning">
        <p>{t('errors.breachEnded')}</p>
        <BackToSignIn network={network} />
      </StatusMessage>
    </NetworkScreen>
  );
}

function BackToSignIn({ network }: { readonly network: DeviceNetwork }) {
  const { t } = useLocale();
  return (
    <Link className="hud-link" to={networkSignInPath(network.code)}>
      {t('networkSignIn.backToSignIn')}
    </Link>
  );
}
