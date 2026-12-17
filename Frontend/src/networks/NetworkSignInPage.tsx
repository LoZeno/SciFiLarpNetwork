import { useEffect, useRef, useState } from 'react';
import { Link, Navigate, useLocation, useNavigate, useParams } from 'react-router-dom';
import type { ApiClient } from '../api/client';
import type { SirenEntity } from '../api/siren';
import { deviceNotRegisteredCode, deviceRegistrationPath } from '../device/deviceApi';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { HudButton } from '../hud/HudButton';
import { HudField } from '../hud/HudField';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { isMessageKey } from '../i18n/messages';
import { maskedCodeInputProps } from '../scanning/maskedCodeInput';
import { QrCapture } from '../scanning/QrCapture';
import {
  characterHomePath,
  characterSessionEndedCode,
  endCharacterSessionActionName,
  findAction,
  isSessionEndedState,
  isSignInRefusal,
  signInActionName,
} from './characterSession';
import { networkSelectionPath, type DeviceNetwork } from './deviceNetworks';
import { NetworkScreen } from './NetworkScreen';
import { NoNetworks } from './NoNetworks';
import { LoadFailure, LoadingPanel, PlayerShell } from './PlayerShell';
import { errorCodeOf, useDeviceNetworks } from './useDeviceNetworks';

const networkNotAllowedCode = 'errors.deviceNetworkNotAllowed';

type Opening =
  | { readonly state: 'opening' }
  | { readonly state: 'open'; readonly entity: SirenEntity }
  | { readonly state: 'failed'; readonly code: string };

/**
 * Opens the network, which runs the server's device check (SPEC-41), then ends any character session of this device,
 * because opening a sign-in screen signs the previous character out (SPEC-43).
 */
async function openNetwork(client: ApiClient, href: string): Promise<SirenEntity> {
  const entity = await client.getResource(href);
  const endSession = findAction(entity, endCharacterSessionActionName);
  if (endSession !== null) {
    await client.submitAction(endSession, {});
  }

  return entity;
}

function useNetworkOpening(network: DeviceNetwork | undefined, attempt: number): Opening {
  const client = useDeviceApiClient();
  const [opening, setOpening] = useState<Opening>({ state: 'opening' });
  const href = network?.href;

  useEffect(() => {
    if (href === undefined) {
      return undefined;
    }

    let active = true;
    setOpening({ state: 'opening' });
    void openNetwork(client, href)
      .then((entity) => {
        if (active) {
          setOpening({ state: 'open', entity });
        }
      })
      .catch((error: unknown) => {
        if (active) {
          setOpening({ state: 'failed', code: errorCodeOf(error) });
        }
      });

    return () => {
      active = false;
    };
  }, [attempt, client, href]);

  return opening;
}

/** The sign-in screen of one network (SPEC-43): an access code, scanned from the network access card or typed. */
export function NetworkSignInPage() {
  const { code } = useParams();
  const location = useLocation();
  const [loadAttempt, setLoadAttempt] = useState(0);
  const [openAttempt, setOpenAttempt] = useState(0);
  const load = useDeviceNetworks(loadAttempt);
  const networks = load.state === 'loaded' ? load.networks : [];
  const network = networks.find((candidate) => candidate.code === code);
  const opening = useNetworkOpening(network, openAttempt);

  if (load.state === 'failed') {
    return load.code === deviceNotRegisteredCode ? (
      <Navigate to={deviceRegistrationPath} replace />
    ) : (
      <PlayerShell offersLanguageChoice>
        <LoadFailure code={load.code} onRetry={() => setLoadAttempt((count) => count + 1)} />
      </PlayerShell>
    );
  }

  if (load.state === 'loading') {
    return (
      <PlayerShell offersLanguageChoice>
        <LoadingPanel />
      </PlayerShell>
    );
  }

  if (network === undefined) {
    return (
      <PlayerShell offersLanguageChoice>
        {networks.length === 0 ? <NoNetworks /> : <NetworkNotFound />}
      </PlayerShell>
    );
  }

  if (opening.state === 'failed' && opening.code === deviceNotRegisteredCode) {
    return <Navigate to={deviceRegistrationPath} replace />;
  }

  return (
    <NetworkScreen network={network} offersLanguageChoice>
      {opening.state === 'opening' && <LoadingPanel />}
      {opening.state === 'failed' && (
        <OpeningFailure
          code={opening.code}
          networkCount={networks.length}
          onRetry={() => setOpenAttempt((count) => count + 1)}
        />
      )}
      {opening.state === 'open' && (
        <SignInPanel
          network={network}
          entity={opening.entity}
          canChooseAnother={networks.length > 1}
          sessionEnded={isSessionEndedState(location.state)}
        />
      )}
    </NetworkScreen>
  );
}

/** The address names no network of this device; it does not say whether such a network exists elsewhere. */
function NetworkNotFound() {
  const { t } = useLocale();
  return (
    <StatusMessage kind="error">
      <h2>{t('networkSignIn.notFoundTitle')}</h2>
      <p>{t('networkSignIn.notFound')}</p>
      <OtherNetworkLink />
    </StatusMessage>
  );
}

/**
 * A refusal is permanent until an organizer changes the device, so it offers the way back to the device's networks
 * instead of Retry; network selection opens the only network of a single-network device by itself.
 */
function OpeningFailure({
  code,
  networkCount,
  onRetry,
}: {
  readonly code: string;
  readonly networkCount: number;
  readonly onRetry: () => void;
}) {
  const { t } = useLocale();
  if (code !== networkNotAllowedCode) {
    return (
      <LoadFailure code={code} onRetry={onRetry}>
        {networkCount > 0 && <OtherNetworkLink />}
      </LoadFailure>
    );
  }

  return (
    <StatusMessage kind="error">
      <p>{t(networkNotAllowedCode)}</p>
      <OtherNetworkLink />
    </StatusMessage>
  );
}

function SignInPanel({
  network,
  entity,
  canChooseAnother,
  sessionEnded,
}: {
  readonly network: DeviceNetwork;
  readonly entity: SirenEntity;
  readonly canChooseAnother: boolean;
  readonly sessionEnded: boolean;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const navigate = useNavigate();
  const [accessCode, setAccessCode] = useState('');
  const [scanning, setScanning] = useState(false);
  const [typingCode, setTypingCode] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);
  const codeFieldRef = useRef<HTMLInputElement>(null);
  const signIn = findAction(entity, signInActionName);

  // The field replaces the button that opened it, so without this the keyboard focus would be lost.
  useEffect(() => {
    if (typingCode) {
      codeFieldRef.current?.focus();
    }
  }, [typingCode]);

  async function submit(value: string) {
    if (signIn === null || value.trim().length === 0 || submitting) {
      return;
    }

    setSubmitting(true);
    setFailure(null);
    setScanning(false);
    setAccessCode('');
    try {
      await client.submitAction(signIn, { accessCode: value });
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
      {sessionEnded && failure === null && (
        <StatusMessage kind="warning">
          <p>{t(characterSessionEndedCode)}</p>
        </StatusMessage>
      )}
      {failure !== null && <SignInFailure code={failure} />}
      {scanning ? (
        <QrCapture
          onScan={(value) => void submit(value)}
          showManualEntry={false}
          startCameraOnMount
        />
      ) : (
        <HudButton
          variant="main"
          disabled={signIn === null || submitting}
          onClick={() => setScanning(true)}
        >
          {t('networkSignIn.scan')}
        </HudButton>
      )}
      {typingCode ? (
        <form
          className="network-sign-in-form"
          onSubmit={(event) => {
            event.preventDefault();
            void submit(accessCode);
          }}
        >
          <HudField label={t('networkSignIn.accessCode')}>
            <input
              ref={codeFieldRef}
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
            disabled={signIn === null || submitting || accessCode.trim().length === 0}
          >
            {t('networkSignIn.signIn')}
          </HudButton>
        </form>
      ) : (
        <HudButton disabled={signIn === null || submitting} onClick={() => setTypingCode(true)}>
          {t('networkSignIn.typeCode')}
        </HudButton>
      )}
      {canChooseAnother && <OtherNetworkLink />}
    </TitledPanel>
  );
}

/** Refusals share one heading, which is also the status word, and say why underneath, so organizers can help. */
function SignInFailure({ code }: { readonly code: string }) {
  const { t } = useLocale();
  if (!isSignInRefusal(code)) {
    return (
      <StatusMessage kind="error">
        <p>{t(isMessageKey(code) ? code : 'errors.requestFailed')}</p>
      </StatusMessage>
    );
  }

  return (
    <StatusMessage kind="error" word={t('networkSignIn.refused')}>
      <p>{t(code)}</p>
    </StatusMessage>
  );
}

function OtherNetworkLink() {
  const { t } = useLocale();
  return (
    <Link className="hud-link" to={networkSelectionPath}>
      {t('networkSignIn.otherNetwork')}
    </Link>
  );
}
