import { useEffect, useRef, useState } from 'react';
import { breachAlertsRelation, computerRelation, hackingChallengesRelation } from '../api/siren';
import { useLoad } from '../api/useLoad';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import {
  neededLevel,
  openEncryptionRequest,
  type OpenedEncryptionRequest,
} from '../encryption/encryptionRequest';
import { LoadingLine } from '../hud/Crt';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { characterLink } from '../networks/characterSession';
import { LoadFailure } from '../networks/PlayerShell';
import { CodeEntry } from '../scanning/CodeEntry';
import { FrontLayer } from '../signedIn/FrontLayer';
import { useSignedInCharacter } from '../signedIn/signedInCharacter';
import { useLostAccess } from '../signedIn/useLostAccess';
import { BreachAlertsSection } from './BreachAlertsSection';
import { loadComputerScreen, type ComputerScreen } from './computer';
import { DatapadEncryptionSection } from './DatapadEncryptionSection';
import { DatapadHackingSection } from './DatapadHackingSection';
import { RemoteBreachEnded } from './RemoteBreachEnded';
import { RemoteHackingSection } from './RemoteHackingSection';
import { EncryptionHelpPanel } from './EncryptionHelpPanel';

const words = {
  scan: 'computer.scan',
  type: 'computer.typeCode',
  field: 'encryption.requestCode',
  submit: 'computer.openRequest',
} as const;

const nothingLoaded: ComputerScreen = {
  openRequest: null,
  requestCodeLength: undefined,
  openDatapadToEncrypt: null,
  openDatapad: null,
  maximumDatapadCodeLength: undefined,
  remoteNetworksHref: null,
};

/** Where characters skilled with computers work (WEBFORM-22), while the session offers it to the character. */
export function ComputerPage() {
  const { t } = useLocale();
  const character = useSignedInCharacter();
  const linked = characterLink(character, computerRelation);
  const href = useRef(linked);
  href.current ??= linked;
  return href.current === null ? (
    <StatusMessage kind="error">
      <p>{t('errors.notFound')}</p>
    </StatusMessage>
  ) : (
    <Computer
      href={href.current}
      alertsHref={characterLink(character, breachAlertsRelation)}
      challengesHref={characterLink(character, hackingChallengesRelation)}
      networkCode={character.networkCode}
    />
  );
}

function Computer({
  href,
  alertsHref,
  challengesHref,
  networkCode,
}: {
  readonly href: string;
  readonly alertsHref: string | null;
  readonly challengesHref: string | null;
  readonly networkCode: string;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const isLostAccess = useLostAccess(networkCode);
  const [attempt, setAttempt] = useState(0);
  const [opened, setOpened] = useState<OpenedEncryptionRequest | null>(null);
  // Both sections may have the same datapad open, so each reads its own again after a change in either.
  const [changes, setChanges] = useState(0);
  const onChanged = () => setChanges((count) => count + 1);
  const load = useLoad(() => loadComputerScreen(client, href), attempt);
  const failedCode = load.state === 'failed' ? load.code : null;
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;

  useEffect(() => {
    if (failedCode !== null) {
      isLostAccessRef.current(failedCode);
    }
  }, [failedCode]);

  const close = () => setOpened(null);
  // While the panel folds away another request may be opened, which must not go on with this one's game.
  const openings = useRef(0);
  function open(request: OpenedEncryptionRequest) {
    openings.current += 1;
    setOpened(request);
  }
  const {
    openRequest,
    openDatapadToEncrypt,
    openDatapad,
    requestCodeLength,
    maximumDatapadCodeLength,
    remoteNetworksHref,
  } = load.state === 'loaded' ? load.value : nothingLoaded;
  return (
    <>
      <TitledPanel title={t('computer.title')} className="network-panel">
        <RemoteBreachEnded />
        {load.state === 'loading' && <LoadingLine />}
        {load.state === 'failed' && (
          <LoadFailure code={load.code} onRetry={() => setAttempt((count) => count + 1)} />
        )}
        {load.state === 'loaded' && alertsHref !== null && challengesHref !== null && (
          <BreachAlertsSection
            href={alertsHref}
            challengesHref={challengesHref}
            isLostAccess={isLostAccess}
          />
        )}
        {openRequest !== null && (
          <>
            <h3>{t('computer.encryptionRequests')}</h3>
            <p>{t('computer.help')}</p>
            <CodeEntry
              words={words}
              maximumLength={requestCodeLength}
              request={(code) => openEncryptionRequest(client, openRequest, code)}
              isLostAccess={isLostAccess}
              valueInFailure={neededLevel}
              onAnswered={open}
            />
          </>
        )}
        {openDatapadToEncrypt !== null && (
          <DatapadEncryptionSection
            open={openDatapadToEncrypt}
            maximumCodeLength={maximumDatapadCodeLength}
            changes={changes}
            isLostAccess={isLostAccess}
            onChanged={onChanged}
          />
        )}
        {openDatapad !== null && challengesHref !== null && (
          <DatapadHackingSection
            open={openDatapad}
            maximumCodeLength={maximumDatapadCodeLength}
            challengesHref={challengesHref}
            networkCode={networkCode}
            changes={changes}
            isLostAccess={isLostAccess}
            onChanged={onChanged}
          />
        )}
        {remoteNetworksHref !== null && challengesHref !== null && (
          <RemoteHackingSection
            networksHref={remoteNetworksHref}
            challengesHref={challengesHref}
            networkCode={networkCode}
            isLostAccess={isLostAccess}
          />
        )}
      </TitledPanel>
      <FrontLayer open={opened !== null} label={t('computer.encryptionRequests')} onDismiss={close}>
        {opened !== null && (
          <EncryptionHelpPanel
            key={openings.current}
            request={opened}
            isLostAccess={isLostAccess}
            onClose={close}
          />
        )}
      </FrontLayer>
    </>
  );
}
