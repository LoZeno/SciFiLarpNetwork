import { useEffect, useMemo, useRef, useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { ApiError, type ActionValue, type ApiSession } from '../api/client';
import { deviceRegistrationRelation, type SirenAction, type SirenEntity } from '../api/siren';
import { LanguageSelector } from '../app/LanguageSelector';
import { useLocale } from '../i18n/LocaleProvider';
import { isMessageKey } from '../i18n/messages';
import { networkTheme } from '../themes/networkThemes';
import { createDeviceApiClient, isDeviceRegistered, linkHref } from './deviceApi';

const administratorRole = 'administrator';
const signInActionName = 'administrator-sign-in';
const signOutActionName = 'administrator-sign-out';
const registerActionName = 'register-device';

/** Codes after which the screen reloads the registration, because the device or the networks changed. */
const reloadingCodes = new Set([
  'errors.concurrentChange',
  'errors.deviceRegistrationRemoved',
  'errors.deviceAlreadyRegistered',
  'errors.networkUnavailable',
]);

interface NetworkChoice {
  readonly networkId: string;
  readonly name: string;
  readonly theme: string;
  readonly isSelected: boolean;
}

interface Registration {
  readonly action: SirenAction;
  readonly deviceName: string | null;
  readonly version: number | null;
  readonly defaultNetworkName: string | null;
  readonly networks: readonly NetworkChoice[];
}

type Step = 'starting' | 'signIn' | 'form' | 'done';

function stringProperty(entity: SirenEntity | undefined, name: string): string | null {
  const value = entity?.properties?.[name];
  return typeof value === 'string' ? value : null;
}

function readNetwork(entity: SirenEntity): NetworkChoice | null {
  const networkId = stringProperty(entity, 'networkId');
  const name = stringProperty(entity, 'name');
  const theme = stringProperty(entity, 'theme');
  return networkId === null || name === null || theme === null
    ? null
    : { networkId, name, theme, isSelected: entity.properties?.isSelected === true };
}

function readRegistration(entity: SirenEntity): Registration | null {
  const action = entity.actions?.[0];
  if (action === undefined) {
    return null;
  }

  const device = entity.properties?.device;
  const deviceRecord =
    typeof device === 'object' && device !== null ? (device as Record<string, unknown>) : null;
  return {
    action,
    deviceName: typeof deviceRecord?.name === 'string' ? deviceRecord.name : null,
    version: typeof deviceRecord?.version === 'number' ? deviceRecord.version : null,
    defaultNetworkName: stringProperty(entity, 'defaultNetworkName'),
    networks: (entity.entities ?? []).map(readNetwork).filter((network) => network !== null),
  };
}

function errorCodeOf(error: unknown): string {
  return error instanceof ApiError ? error.code : 'errors.requestFailed';
}

/**
 * Registers this browser as a device, or changes the networks of a registered device. An administrator signs in
 * first; the session lives only in memory and ends after registering, cancelling, or leaving the screen.
 */
export function DeviceRegistrationPage() {
  const { locale, t } = useLocale();
  const navigate = useNavigate();
  const localeRef = useRef(locale);
  localeRef.current = locale;
  const sessionRef = useRef<ApiSession | null>(null);
  const signInAttemptRef = useRef(0);
  const client = useMemo(
    () =>
      createDeviceApiClient(
        () => localeRef.current,
        () => sessionRef.current?.token ?? null,
      ),
    [],
  );
  const [step, setStep] = useState<Step>('starting');
  const [signInAction, setSignInAction] = useState<SirenAction | null>(null);
  const [deviceRegistered, setDeviceRegistered] = useState(false);
  const [userName, setUserName] = useState('');
  const [password, setPassword] = useState('');
  const [registration, setRegistration] = useState<Registration | null>(null);
  const [deviceName, setDeviceName] = useState('');
  const [selected, setSelected] = useState<ReadonlySet<string>>(new Set());
  const [messageKey, setMessageKey] = useState<string | null>(null);
  const [doneKey, setDoneKey] = useState('deviceRegistration.registered');
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    let active = true;
    void Promise.all([client.discover(), isDeviceRegistered(client)])
      .then(([version, registered]) => {
        if (active) {
          setSignInAction(
            version.actions?.find((action) => action.name === signInActionName) ?? null,
          );
          setDeviceRegistered(registered);
          setStep('signIn');
        }
      })
      .catch((error: unknown) => {
        if (active) {
          setMessageKey(errorCodeOf(error));
          setStep('signIn');
        }
      });

    return () => {
      active = false;
      signInAttemptRef.current += 1;
      void signOut();
    };
  }, [client]);

  async function signOut() {
    const session = sessionRef.current;
    if (session === null) {
      return;
    }

    const action = session.entity.actions?.find(
      (candidate) => candidate.name === signOutActionName,
    );
    try {
      if (action !== undefined) {
        await client.submitAction(action, {});
      }
    } catch {
      // The server ends the session at its expiry; the screen forgets the token now either way.
    } finally {
      sessionRef.current = null;
    }
  }

  async function loadRegistration(keepSelection: boolean) {
    const version = await client.discover();
    const href = linkHref(version, deviceRegistrationRelation);
    if (href === null) {
      throw new ApiError(403, 'errors.forbidden');
    }

    const loaded = readRegistration(await client.getResource(href));
    if (loaded === null) {
      throw new ApiError(500, 'errors.requestFailed');
    }

    setRegistration(loaded);
    if (!keepSelection) {
      setSelected(
        new Set(
          loaded.networks
            .filter((network) => network.isSelected)
            .map((network) => network.networkId),
        ),
      );
    }
  }

  async function submitSignIn(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (signInAction === null) {
      setMessageKey('errors.requestFailed');
      return;
    }

    const attempt = ++signInAttemptRef.current;
    const isCancelled = () => attempt !== signInAttemptRef.current;
    setBusy(true);
    setMessageKey(null);
    try {
      sessionRef.current = await client.signIn(signInAction, { userName, password });
      if (isCancelled()) {
        await signOut();
        return;
      }

      setPassword('');
      if (sessionRef.current.entity.properties?.role !== administratorRole) {
        await signOut();
        setMessageKey('deviceRegistration.readerRefused');
        return;
      }

      await loadRegistration(false);
      if (isCancelled()) {
        return;
      }

      setDeviceName('');
      setStep('form');
    } catch (error: unknown) {
      await signOut();
      if (!isCancelled()) {
        setMessageKey(errorCodeOf(error));
      }
    } finally {
      setBusy(false);
    }
  }

  function toggle(networkId: string) {
    setSelected((current) => {
      const next = new Set(current);
      if (!next.delete(networkId)) {
        next.add(networkId);
      }
      return next;
    });
  }

  async function submitRegistration(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (registration === null) {
      return;
    }

    const isNew = registration.action.name === registerActionName;
    const networkIds = registration.networks
      .map((network) => network.networkId)
      .filter((networkId) => selected.has(networkId));
    const values: Record<string, ActionValue> = isNew
      ? { name: deviceName, networkIds }
      : { version: registration.version ?? 0, networkIds };
    setBusy(true);
    setMessageKey(null);
    try {
      await client.submitAction(registration.action, values);
      await signOut();
      setDoneKey(isNew ? 'deviceRegistration.registered' : 'deviceRegistration.saved');
      setStep('done');
    } catch (error: unknown) {
      await handleRegistrationError(errorCodeOf(error));
    } finally {
      setBusy(false);
    }
  }

  async function handleRegistrationError(code: string) {
    if (code === 'errors.unauthorized' || code === 'errors.forbidden') {
      await signOut();
      setMessageKey(code);
      setStep('signIn');
      return;
    }

    setMessageKey(code);
    if (reloadingCodes.has(code)) {
      try {
        await loadRegistration(code === 'errors.concurrentChange');
      } catch (error: unknown) {
        setMessageKey(errorCodeOf(error));
      }
    }
  }

  async function cancel() {
    signInAttemptRef.current += 1;
    await signOut();
    if (deviceRegistered) {
      navigate('/');
      return;
    }

    setRegistration(null);
    setPassword('');
    setMessageKey(null);
    setStep('signIn');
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
        <h1>
          {registration?.deviceName == null
            ? t('deviceRegistration.title')
            : t('deviceRegistration.changeTitle')}
        </h1>
        {messageKey !== null && (
          <p className="form-message" role="alert">
            {t(isMessageKey(messageKey) ? messageKey : 'errors.requestFailed')}
          </p>
        )}
        {step === 'starting' && (
          <div className="loading-panel" role="status" aria-live="polite">
            <span className="loading-indicator" aria-hidden="true" />
            <span>{t('common.loading')}</span>
          </div>
        )}
        {step === 'signIn' && (
          <form className="action-form" onSubmit={submitSignIn}>
            <p>{t('deviceRegistration.signInIntro')}</p>
            <label className="field">
              <span>{t('management.userName')}</span>
              <input
                name="userName"
                autoComplete="off"
                value={userName}
                onChange={(event) => setUserName(event.currentTarget.value)}
              />
            </label>
            <label className="field">
              <span>{t('management.password')}</span>
              <input
                name="password"
                type="password"
                autoComplete="new-password"
                value={password}
                onChange={(event) => setPassword(event.currentTarget.value)}
              />
            </label>
            <div className="form-buttons">
              <button className="button button-primary" type="submit" disabled={busy}>
                {t('management.signIn')}
              </button>
              <button
                className="button button-secondary"
                type="button"
                onClick={() => void cancel()}
              >
                {t('common.cancel')}
              </button>
            </div>
          </form>
        )}
        {step === 'form' && registration !== null && (
          <RegistrationForm
            registration={registration}
            deviceName={deviceName}
            selected={selected}
            busy={busy}
            onDeviceNameChange={setDeviceName}
            onToggle={toggle}
            onSubmit={submitRegistration}
            onCancel={() => void cancel()}
          />
        )}
        {step === 'done' && (
          <section className="welcome-panel" role="status">
            <span className="status-indicator" aria-hidden="true" />
            <div className="done-panel">
              <h2>{t(doneKey)}</h2>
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

function RegistrationForm({
  registration,
  deviceName,
  selected,
  busy,
  onDeviceNameChange,
  onToggle,
  onSubmit,
  onCancel,
}: {
  readonly registration: Registration;
  readonly deviceName: string;
  readonly selected: ReadonlySet<string>;
  readonly busy: boolean;
  readonly onDeviceNameChange: (name: string) => void;
  readonly onToggle: (networkId: string) => void;
  readonly onSubmit: (event: FormEvent<HTMLFormElement>) => void;
  readonly onCancel: () => void;
}) {
  const { t } = useLocale();
  const isNew = registration.action.name === registerActionName;
  const hint =
    registration.defaultNetworkName === null
      ? t('deviceRegistration.hintNoDefault')
      : t('deviceRegistration.hint').replaceAll('{0}', registration.defaultNetworkName);
  const canSubmit =
    !busy &&
    registration.networks.some((network) => selected.has(network.networkId)) &&
    (!isNew || deviceName.trim() !== '');

  return (
    <form className="action-form device-registration-form" onSubmit={onSubmit}>
      {isNew ? (
        <label className="field">
          <span>{t('deviceRegistration.deviceName')}</span>
          <input
            name="deviceName"
            maxLength={64}
            value={deviceName}
            onChange={(event) => onDeviceNameChange(event.currentTarget.value)}
          />
        </label>
      ) : (
        <p className="device-name">
          {t('deviceRegistration.registeredAs').replace('{0}', registration.deviceName ?? '')}
        </p>
      )}
      {registration.defaultNetworkName === null && (
        <p className="notice device-warning" role="status">
          {t('deviceRegistration.noDefaultNetwork')}
        </p>
      )}
      {registration.networks.length === 0 ? (
        <p className="notice" role="status">
          {t('deviceRegistration.noNetworks')}
        </p>
      ) : (
        <fieldset className="network-choices">
          <legend>{t('deviceRegistration.networks')}</legend>
          {registration.networks.map((network) => {
            const isSelected = selected.has(network.networkId);
            return (
              <button
                key={network.networkId}
                type="button"
                className={isSelected ? 'network-choice network-choice-selected' : 'network-choice'}
                aria-pressed={isSelected}
                style={{ backgroundColor: networkTheme(network.theme).base }}
                onClick={() => onToggle(network.networkId)}
              >
                <span className="network-choice-mark" aria-hidden="true">
                  {isSelected ? '✓' : ''}
                </span>
                <span>{network.name}</span>
              </button>
            );
          })}
        </fieldset>
      )}
      <p className="device-hint">{hint}</p>
      <div className="form-buttons">
        <button className="button button-primary" type="submit" disabled={!canSubmit}>
          {isNew ? t('deviceRegistration.register') : t('deviceRegistration.save')}
        </button>
        <button className="button button-secondary" type="button" onClick={onCancel}>
          {t('common.cancel')}
        </button>
      </div>
    </form>
  );
}
