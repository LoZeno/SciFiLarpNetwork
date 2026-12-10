import { useEffect, useMemo, useRef, useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { ApiError, type ApiClient } from '../api/client';
import { deviceRegistrationRelation, type SirenAction, type SirenEntity } from '../api/siren';
import { LanguageSelector } from '../app/LanguageSelector';
import { useLocale } from '../i18n/LocaleProvider';
import { isMessageKey } from '../i18n/messages';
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

  return (
    <div className="application-shell device-registration">
      <header className="top-bar">
        <span className="brand">
          <span className="brand-mark" aria-hidden="true">
            S
          </span>
          <span>{t('app.name')}</span>
        </span>
        <LanguageSelector />
      </header>
      <main className="main-content device-registration-content">
        <h1>{t('deviceRegistration.title')}</h1>
        {messageKey !== null && (
          <p className="form-message" role="alert">
            {t(isMessageKey(messageKey) ? messageKey : 'errors.requestFailed')}
          </p>
        )}
        {step === 'loading' && (
          <div className="loading-panel" role="status" aria-live="polite">
            <span className="loading-indicator" aria-hidden="true" />
            <span>{t('common.loading')}</span>
          </div>
        )}
        {step === 'ready' && registration?.kind === 'new' && (
          <form className="action-form device-registration-form" onSubmit={submit}>
            <p>{t('deviceRegistration.codeIntro')}</p>
            <label className="field">
              <span>{t('deviceRegistration.code')}</span>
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
            </label>
            <label className="field">
              <span>{t('deviceRegistration.deviceName')}</span>
              <input
                name="deviceName"
                maxLength={64}
                value={deviceName}
                onChange={(event) => setDeviceName(event.currentTarget.value)}
              />
            </label>
            <div className="form-buttons">
              <button
                className="button button-primary"
                type="submit"
                disabled={busy || code.trim() === '' || deviceName.trim() === ''}
              >
                {t('deviceRegistration.register')}
              </button>
            </div>
          </form>
        )}
        {step === 'ready' && registration?.kind === 'registered' && (
          <RegisteredDevice registration={registration} onContinue={() => navigate('/')} />
        )}
        {step === 'done' && (
          <section className="welcome-panel" role="status">
            <span className="status-indicator" aria-hidden="true" />
            <div className="done-panel">
              <h2>{t('deviceRegistration.registered')}</h2>
              <button className="button button-primary" type="button" onClick={() => navigate('/')}>
                {t('deviceRegistration.continue')}
              </button>
            </div>
          </section>
        )}
      </main>
    </div>
  );
}

function RegisteredDevice({
  registration,
  onContinue,
}: {
  readonly registration: Extract<Registration, { kind: 'registered' }>;
  readonly onContinue: () => void;
}) {
  const { t } = useLocale();
  return (
    <section className="action-form device-registration-form">
      <p className="device-name">
        {t('deviceRegistration.registeredAs').replace('{0}', registration.deviceName)}
      </p>
      <h2>{t('deviceRegistration.networks')}</h2>
      <ul className="network-choices device-networks">
        {registration.networks.map((network) => (
          <li
            key={network.networkId}
            className="network-choice network-choice-selected"
            style={{ backgroundColor: networkTheme(network.theme).base }}
          >
            {network.name}
          </li>
        ))}
      </ul>
      <p className="device-hint">{t('deviceRegistration.changeInManagement')}</p>
      <div className="form-buttons">
        <button className="button button-primary" type="button" onClick={onContinue}>
          {t('deviceRegistration.continue')}
        </button>
      </div>
    </section>
  );
}
