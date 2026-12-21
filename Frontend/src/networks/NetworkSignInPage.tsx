import { useEffect, useRef, useState } from 'react';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import { deviceNotRegisteredCode, deviceRegistrationPath } from '../device/deviceApi';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { HudButton } from '../hud/HudButton';
import { HudField } from '../hud/HudField';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { Unrolling } from '../hud/Unrolling';
import { useLocale } from '../i18n/LocaleProvider';
import { maskedCodeInputProps } from '../scanning/maskedCodeInput';
import { QrCapture } from '../scanning/QrCapture';
import {
  characterHomePath,
  characterSessionEndedCode,
  findAction,
  readSignInArrival,
  signInActionName,
  type SignInArrival,
} from './characterSession';
import { createCredentialsPath } from './deviceNetworks';
import { OpenNetworkPage, type OpenedNetwork } from './OpenNetworkPage';
import { OtherNetworkLink } from './OtherNetworkLink';
import { SignInFailure } from './SignInFailure';
import { errorCodeOf } from './useDeviceNetworks';

/** The one way to sign in that is open; it takes the place of its button, and opening another closes it. */
type SignInWay = 'none' | 'scan' | 'accessCode' | 'password';

/**
 * The sign-in screen of one network: an access code, scanned from the network access card or typed (SPEC-43), or a
 * username and password (SPEC-45).
 */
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
  const client = useDeviceApiClient();
  const navigate = useNavigate();
  const [accessCode, setAccessCode] = useState('');
  const [userName, setUserName] = useState('');
  const [password, setPassword] = useState('');
  const [openWay, setOpenWay] = useState<SignInWay>('none');
  const [submitting, setSubmitting] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);
  const firstFieldRef = useRef<HTMLInputElement>(null);
  const signIn = findAction(entity, signInActionName);
  const unavailable = signIn === null || submitting;

  // The fields replace the button that opened them, so without this the keyboard focus would be lost.
  useEffect(() => {
    firstFieldRef.current?.focus();
  }, [openWay]);

  /** On a shared device, the next person must not find a code or password that still works. */
  function forgetSecrets() {
    setAccessCode('');
    setPassword('');
  }

  function open(way: SignInWay) {
    forgetSecrets();
    setOpenWay(way);
  }

  async function submit(values: Readonly<Record<string, string>>) {
    if (unavailable || Object.values(values).some((value) => value.trim().length === 0)) {
      return;
    }

    setSubmitting(true);
    setFailure(null);
    setOpenWay((way) => (way === 'scan' ? 'none' : way));
    forgetSecrets();
    try {
      await client.submitAction(signIn, values);
      navigate(characterHomePath(network.code));
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (code === deviceNotRegisteredCode) {
        navigate(deviceRegistrationPath, { replace: true });
        return;
      }

      setFailure(code);
      setSubmitting(false);
    }
  }

  return (
    <TitledPanel title={t('networkSignIn.signIn')} className="network-panel">
      {arrival === 'sessionEnded' && failure === null && (
        <StatusMessage kind="warning">
          <p>{t(characterSessionEndedCode)}</p>
        </StatusMessage>
      )}
      {arrival === 'signedOut' && failure === null && (
        <StatusMessage kind="success">
          <p>{t('networkSignIn.signedOut')}</p>
        </StatusMessage>
      )}
      {failure !== null && <SignInFailure code={failure} />}
      <Unrolling shown={openWay === 'scan'}>
        {openWay === 'scan' ? (
          <QrCapture
            onScan={(value) => void submit({ accessCode: value })}
            showManualEntry={false}
            startCameraOnMount
          />
        ) : (
          <HudButton variant="main" disabled={unavailable} onClick={() => open('scan')}>
            {t('networkSignIn.scan')}
          </HudButton>
        )}
      </Unrolling>
      <Unrolling shown={openWay === 'accessCode'}>
        {openWay === 'accessCode' ? (
          <form
            className="network-sign-in-form"
            onSubmit={(event) => {
              event.preventDefault();
              void submit({ accessCode });
            }}
          >
            <HudField label={t('networkSignIn.accessCode')}>
              <input
                ref={firstFieldRef}
                {...maskedCodeInputProps()}
                autoComplete="off"
                autoCapitalize="characters"
                spellCheck={false}
                value={accessCode}
                disabled={submitting}
                onChange={(event) => setAccessCode(event.currentTarget.value)}
              />
            </HudField>
            <HudButton
              variant="main"
              type="submit"
              disabled={unavailable || accessCode.trim().length === 0}
            >
              {t('networkSignIn.signIn')}
            </HudButton>
          </form>
        ) : (
          <HudButton disabled={unavailable} onClick={() => open('accessCode')}>
            {t('networkSignIn.typeCode')}
          </HudButton>
        )}
      </Unrolling>
      <Unrolling shown={openWay === 'password'}>
        {openWay === 'password' ? (
          <form
            className="network-sign-in-form"
            onSubmit={(event) => {
              event.preventDefault();
              void submit({ userName, password });
            }}
          >
            <HudField label={t('networkSignIn.userName')}>
              <input
                ref={firstFieldRef}
                type="text"
                autoComplete="off"
                autoCapitalize="none"
                spellCheck={false}
                value={userName}
                disabled={submitting}
                onChange={(event) => setUserName(event.currentTarget.value)}
              />
            </HudField>
            <HudField label={t('networkSignIn.password')}>
              <input
                {...maskedCodeInputProps()}
                autoComplete="off"
                autoCapitalize="none"
                spellCheck={false}
                value={password}
                disabled={submitting}
                onChange={(event) => setPassword(event.currentTarget.value)}
              />
            </HudField>
            <HudButton
              variant="main"
              type="submit"
              disabled={unavailable || userName.trim().length === 0 || password.trim().length === 0}
            >
              {t('networkSignIn.signIn')}
            </HudButton>
          </form>
        ) : (
          <HudButton disabled={unavailable} onClick={() => open('password')}>
            {t('networkSignIn.usePassword')}
          </HudButton>
        )}
      </Unrolling>
      <Link className="hud-link" to={createCredentialsPath(network.code)}>
        {t('networkSignIn.createCredentials')}
      </Link>
      {canChooseAnother && <OtherNetworkLink />}
    </TitledPanel>
  );
}
