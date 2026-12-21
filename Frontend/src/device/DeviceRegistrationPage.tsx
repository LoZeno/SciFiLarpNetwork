import { useEffect, useMemo, useRef, useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { ApiError, type ApiClient } from '../api/client';
import { deviceRegistrationRelation, type SirenAction, type SirenEntity } from '../api/siren';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { HudField } from '../hud/HudField';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { Unrolling } from '../hud/Unrolling';
import { useLocale } from '../i18n/LocaleProvider';
import { isMessageKey } from '../i18n/messages';
import { PlayerShell } from '../networks/PlayerShell';
import { networkTheme } from '../themes/networkThemes';
import { createDeviceApiClient, linkHref } from './deviceApi';

/** Codes after which the screen reloads the registration, because the device changed meanwhile. */
const reloadingCodes = new Set(['errors.deviceAlreadyRegistered']);

interface DeviceNetwork {
  readonly networkId: string;
  readonly name: string;
  readonly theme: string;
}

type Registration =
  | { readonly kind: 'new'; readonly action: SirenAction }
  | {
      readonly kind: 'registered';
      readonly deviceName: string;
      readonly networks: readonly DeviceNetwork[];
    };

type Step = 'loading' | 'ready' | 'done' | 'failed';

function stringProperty(entity: SirenEntity | undefined, name: string): string | null {
  const value = entity?.properties?.[name];
  return typeof value === 'string' ? value : null;
}

function readNetwork(entity: SirenEntity): DeviceNetwork | null {
  const networkId = stringProperty(entity, 'networkId');
  const name = stringProperty(entity, 'name');
  const theme = stringProperty(entity, 'theme');
  return networkId === null || name === null || theme === null ? null : { networkId, name, theme };
}

function readRegistration(entity: SirenEntity): Registration | null {
  const action = entity.actions?.[0];
  if (action !== undefined) {
    return { kind: 'new', action };
  }

  const device = entity.properties?.device;
  const name =
    typeof device === 'object' && device !== null
      ? (device as Record<string, unknown>).name
      : undefined;
  return typeof name === 'string'
    ? {
        kind: 'registered',
        deviceName: name,
        networks: (entity.entities ?? []).map(readNetwork).filter((network) => network !== null),
      }
    : null;
}

async function loadRegistration(client: ApiClient): Promise<Registration> {
  const href = linkHref(await client.discover(), deviceRegistrationRelation);
  const loaded = href === null ? null : readRegistration(await client.getResource(href));
  if (loaded === null) {
    throw new ApiError(500, 'errors.requestFailed');
  }

  return loaded;
}

function errorCodeOf(error: unknown): string {
  return error instanceof ApiError ? error.code : 'errors.requestFailed';
}

/**
 * Registers this browser as a device with a one-time registration code an administrator issued in the Management
 * app, or shows a registered device its name and networks. Nobody signs in here.
 */
export function DeviceRegistrationPage() {
  const { locale, t } = useLocale();
  const navigate = useNavigate();
  const localeRef = useRef(locale);
  localeRef.current = locale;
  const client = useMemo(() => createDeviceApiClient(() => localeRef.current), []);
  const [step, setStep] = useState<Step>('loading');
  const [registration, setRegistration] = useState<Registration | null>(null);
  const [code, setCode] = useState('');
  const [deviceName, setDeviceName] = useState('');
  const [messageKey, setMessageKey] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    let active = true;
    void loadRegistration(client)
      .then((loaded) => {
        if (active) {
          setRegistration(loaded);
          setStep('ready');
        }
      })
      .catch((error: unknown) => {
        if (active) {
          setMessageKey(errorCodeOf(error));
          setStep('failed');
        }
      });

    return () => {
      active = false;
    };
  }, [client]);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (registration?.kind !== 'new') {
      return;
    }

    setBusy(true);
    setMessageKey(null);
    try {
      await client.submitAction(registration.action, { code, name: deviceName });
      setStep('done');
    } catch (error: unknown) {
      const errorCode = errorCodeOf(error);
      setMessageKey(errorCode);
      if (reloadingCodes.has(errorCode)) {
        try {
          setRegistration(await loadRegistration(client));
        } catch (reloadError: unknown) {
          setMessageKey(errorCodeOf(reloadError));
        }
      }
    } finally {
      setBusy(false);
    }
  }

  if (step === 'loading') {
    return (
      <PlayerShell className="device-registration" offersLanguageChoice>
        <LoadingLine />
      </PlayerShell>
    );
  }

  return (
    <PlayerShell className="device-registration" offersLanguageChoice>
      <TitledPanel title={t('deviceRegistration.title')} headingLevel={1}>
        {messageKey !== null && (
          <StatusMessage kind="error">
            <p>{t(isMessageKey(messageKey) ? messageKey : 'errors.requestFailed')}</p>
          </StatusMessage>
        )}
        <Unrolling shown={step}>
          {step === 'ready' && registration?.kind === 'new' && (
            <form className="device-registration-form hud-stack" onSubmit={submit}>
              <p>{t('deviceRegistration.codeIntro')}</p>
              <HudField label={t('deviceRegistration.code')}>
                <input
                  name="code"
                  className="registration-code-input"
                  autoComplete="off"
                  autoCapitalize="characters"
                  spellCheck={false}
                  maxLength={64}
                  value={code}
                  onChange={(event) => setCode(event.currentTarget.value)}
                />
              </HudField>
              <HudField label={t('deviceRegistration.deviceName')}>
                <input
                  name="deviceName"
                  maxLength={64}
                  value={deviceName}
                  onChange={(event) => setDeviceName(event.currentTarget.value)}
                />
              </HudField>
              <div className="form-buttons">
                <HudButton
                  variant="main"
                  type="submit"
                  disabled={busy || code.trim() === '' || deviceName.trim() === ''}
                >
                  {t('deviceRegistration.register')}
                </HudButton>
              </div>
            </form>
          )}
          {step === 'ready' && registration?.kind === 'registered' && (
            <RegisteredDevice registration={registration} onContinue={() => navigate('/')} />
          )}
          {step === 'done' && (
            <StatusMessage kind="success">
              <h2>{t('deviceRegistration.registered')}</h2>
              <HudButton variant="main" onClick={() => navigate('/')}>
                {t('deviceRegistration.continue')}
              </HudButton>
            </StatusMessage>
          )}
        </Unrolling>
      </TitledPanel>
    </PlayerShell>
  );
}

/** Each network chip carries its own resolved theme and is filled with that theme's base colour (SPEC-53). */
function RegisteredDevice({
  registration,
  onContinue,
}: {
  readonly registration: Extract<Registration, { kind: 'registered' }>;
  readonly onContinue: () => void;
}) {
  const { t } = useLocale();
  return (
    <div className="device-registration-form hud-stack">
      <p className="device-name">
        {t('deviceRegistration.registeredAs').replace('{0}', registration.deviceName)}
      </p>
      <h2>{t('deviceRegistration.networks')}</h2>
      <ul className="device-networks hud-arrivals">
        {registration.networks.map((network) => (
          <li
            key={network.networkId}
            className="network-chip hud-main-frame hud-cut hud-frame"
            data-theme={networkTheme(network.theme).name}
          >
            {network.name}
          </li>
        ))}
      </ul>
      <p className="device-hint">{t('deviceRegistration.changeInManagement')}</p>
      <div className="form-buttons">
        <HudButton variant="main" onClick={onContinue}>
          {t('deviceRegistration.continue')}
        </HudButton>
      </div>
    </div>
  );
}
