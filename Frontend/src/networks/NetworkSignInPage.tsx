import { Link, useLocation, useNavigate } from 'react-router-dom';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import {
  characterHomePath,
  characterSessionEndedCode,
  findAction,
  readSignInArrival,
  signInActionName,
  type SignInArrival,
} from './characterSession';
import { createCredentialsPath, hackingAccessPath } from './deviceNetworks';
import { OpenNetworkPage, type OpenedNetwork } from './OpenNetworkPage';
import { OtherNetworkLink } from './OtherNetworkLink';
import { SignInWays } from './SignInWays';

/** The sign-in screen of one network, with the ways of `SignInWays`. */
export function NetworkSignInPage() {
  const location = useLocation();
  return (
    <OpenNetworkPage>
      {(opened) => <SignInPanel {...opened} arrival={readSignInArrival(location.state)} />}
    </OpenNetworkPage>
  );
}

function SignInPanel({
  network,
  entity,
  canChooseAnother,
  arrival,
}: OpenedNetwork & { readonly arrival: SignInArrival | null }) {
  const { t } = useLocale();
  const navigate = useNavigate();
  return (
    <TitledPanel title={t('networkSignIn.signIn')} className="network-panel">
      <SignInWays
        action={findAction(entity, signInActionName)}
        submitLabel={t('networkSignIn.signIn')}
        notice={arrival !== null && <ArrivalNotice arrival={arrival} />}
        onAccepted={() => navigate(characterHomePath(network.code))}
      />
      <Link className="hud-link" to={createCredentialsPath(network.code)}>
        {t('networkSignIn.createCredentials')}
      </Link>
      <Link className="hud-link" to={hackingAccessPath(network.code)}>
        {t('networkSignIn.hackingAccess')}
      </Link>
      {canChooseAnother && <OtherNetworkLink />}
    </TitledPanel>
  );
}

function ArrivalNotice({ arrival }: { readonly arrival: SignInArrival }) {
  const { t } = useLocale();
  return arrival === 'sessionEnded' ? (
    <StatusMessage kind="warning">
      <p>{t(characterSessionEndedCode)}</p>
    </StatusMessage>
  ) : (
    <StatusMessage kind="success">
      <p>{t('networkSignIn.signedOut')}</p>
    </StatusMessage>
  );
}
