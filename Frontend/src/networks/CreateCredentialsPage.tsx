import { useState, type FormEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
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
import { characterHomePath, createCredentialsActionName, findAction } from './characterSession';
import { networkSignInPath, type DeviceNetwork } from './deviceNetworks';
import { OpenNetworkPage, type OpenedNetwork } from './OpenNetworkPage';
import { SignInFailure } from './SignInFailure';
import { errorCodeOf } from './useDeviceNetworks';

const passwordsDoNotMatchCode = 'accounts.passwordsDoNotMatch';

interface CredentialsForm {
  readonly accessCode: string;
  readonly userName: string;
  readonly password: string;
  readonly confirmPassword: string;
}

const emptyForm: CredentialsForm = {
  accessCode: '',
  userName: '',
  password: '',
  confirmPassword: '',
};

/** The fields each refusal is about, emptied so that only they are typed again. */
const refusedFields: Readonly<Record<string, Partial<CredentialsForm>>> = {
  'errors.signInNotRecognised': { accessCode: '' },
  'errors.invalidSignInUserName': { userName: '' },
  'errors.signInUserNameAlreadyUsed': { userName: '' },
  'errors.invalidSignInPassword': { password: '', confirmPassword: '' },
  [passwordsDoNotMatchCode]: { password: '', confirmPassword: '' },
};

/** Where a character creates or replaces its username and password with its access code (SPEC-45). */
export function CreateCredentialsPage() {
  return <OpenNetworkPage>{(opened) => <CreateCredentialsPanel {...opened} />}</OpenNetworkPage>;
}

function CreateCredentialsPanel({ network, entity }: OpenedNetwork) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const navigate = useNavigate();
  const [form, setForm] = useState(emptyForm);
  const [scanning, setScanning] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);
  const [signInRefusal, setSignInRefusal] = useState<string | null>(null);
  const create = findAction(entity, createCredentialsActionName);
  const complete = Object.values(form).every((value) => value.trim().length > 0);

  function change(values: Partial<CredentialsForm>) {
    setForm((current) => ({ ...current, ...values }));
  }

  function refuse(code: string) {
    setFailure(code);
    change(refusedFields[code] ?? {});
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (create === null || !complete || submitting) {
      return;
    }

    const { confirmPassword, ...credentials } = form;
    if (credentials.password !== confirmPassword) {
      refuse(passwordsDoNotMatchCode);
      return;
    }

    setSubmitting(true);
    setFailure(null);
    setScanning(false);
    try {
      const saved = await client.submitAction(create, credentials);
      const refusal = saved?.properties?.signInRefusal;
      if (typeof refusal === 'string') {
        setForm(emptyForm);
        setSignInRefusal(refusal);
      } else {
        navigate(characterHomePath(network.code));
      }
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (code === deviceNotRegisteredCode) {
        navigate(deviceRegistrationPath, { replace: true });
        return;
      }

      refuse(code);
      setSubmitting(false);
    }
  }

  if (signInRefusal !== null) {
    return <SavedWithoutSignIn network={network} refusal={signInRefusal} />;
  }

  return (
    <TitledPanel title={t('networkSignIn.createCredentials')} className="network-panel">
      {failure !== null && <SignInFailure code={failure} />}
      <p>{t('networkSignIn.credentialsReplace')}</p>
      <Unrolling shown={scanning}>
        {scanning ? (
          <QrCapture
            onScan={(accessCode) => {
              change({ accessCode });
              setScanning(false);
            }}
            showManualEntry={false}
            startCameraOnMount
          />
        ) : (
          <HudButton disabled={create === null || submitting} onClick={() => setScanning(true)}>
            {t('networkSignIn.scan')}
          </HudButton>
        )}
      </Unrolling>
      <form className="network-credentials-form" onSubmit={(event) => void submit(event)}>
        <HudField label={t('networkSignIn.accessCode')}>
          <input
            {...maskedCodeInputProps()}
            autoComplete="off"
            autoCapitalize="characters"
            spellCheck={false}
            value={form.accessCode}
            disabled={submitting}
            onChange={(event) => change({ accessCode: event.currentTarget.value })}
          />
        </HudField>
        <HudField label={t('networkSignIn.userName')}>
          <input
            type="text"
            autoComplete="off"
            autoCapitalize="none"
            spellCheck={false}
            value={form.userName}
            disabled={submitting}
            onChange={(event) => change({ userName: event.currentTarget.value })}
          />
        </HudField>
        <HudField label={t('networkSignIn.password')}>
          <input
            {...maskedCodeInputProps()}
            autoComplete="off"
            autoCapitalize="none"
            spellCheck={false}
            value={form.password}
            disabled={submitting}
            onChange={(event) => change({ password: event.currentTarget.value })}
          />
        </HudField>
        <HudField label={t('accounts.confirmPassword')}>
          <input
            {...maskedCodeInputProps()}
            autoComplete="off"
            autoCapitalize="none"
            spellCheck={false}
            value={form.confirmPassword}
            disabled={submitting}
            onChange={(event) => change({ confirmPassword: event.currentTarget.value })}
          />
        </HudField>
        <HudButton
          variant="main"
          type="submit"
          disabled={create === null || submitting || !complete}
        >
          {t('networkSignIn.createCredentials')}
        </HudButton>
      </form>
      <BackToSignInLink network={network} />
    </TitledPanel>
  );
}

/** The credentials work from now on, but the character may not sign in to this network now. */
function SavedWithoutSignIn({
  network,
  refusal,
}: {
  readonly network: DeviceNetwork;
  readonly refusal: string;
}) {
  const { t } = useLocale();
  return (
    <TitledPanel title={t('networkSignIn.createCredentials')} className="network-panel">
      <StatusMessage kind="success">
        <p>{t('networkSignIn.credentialsSaved')}</p>
      </StatusMessage>
      <SignInFailure code={refusal} />
      <BackToSignInLink network={network} />
    </TitledPanel>
  );
}

function BackToSignInLink({ network }: { readonly network: DeviceNetwork }) {
  const { t } = useLocale();
  return (
    <Link className="hud-link" to={networkSignInPath(network.code)}>
      {t('networkSignIn.backToSignIn')}
    </Link>
  );
}
