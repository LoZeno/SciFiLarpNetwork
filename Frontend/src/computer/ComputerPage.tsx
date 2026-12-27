import { useEffect, useRef, useState } from 'react';
import { computerRelation } from '../api/siren';
import { useLoad } from '../api/useLoad';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import {
  openEncryptionRequest,
  type OpenedEncryptionRequest,
} from '../encryption/encryptionRequest';
import { LoadingLine } from '../hud/Crt';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';
import { CodeEntry } from '../scanning/CodeEntry';
import { FrontLayer } from '../signedIn/FrontLayer';
import { useSignedInCharacter } from '../signedIn/signedInCharacter';
import { useLostAccess } from '../signedIn/useLostAccess';
import { loadComputerScreen } from './computer';
import { EncryptionHelpPanel } from './EncryptionHelpPanel';

const words = {
  scan: 'computer.scan',
  type: 'computer.typeCode',
  field: 'encryption.requestCode',
  submit: 'computer.openRequest',
} as const;

/** Where characters skilled with computers work (WEBFORM-22), while the session offers it to the character. */
export function ComputerPage() {
  const { t } = useLocale();
  const { links, networkCode } = useSignedInCharacter();
  const linked = links.find(({ rel }) => rel.includes(computerRelation))?.href;
  const href = useRef(linked);
  href.current ??= linked;
  return href.current === undefined ? (
    <StatusMessage kind="error">
      <p>{t('errors.notFound')}</p>
    </StatusMessage>
  ) : (
    <Computer href={href.current} networkCode={networkCode} />
  );
}

function Computer({ href, networkCode }: { readonly href: string; readonly networkCode: string }) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const isLostAccess = useLostAccess(networkCode);
  const [attempt, setAttempt] = useState(0);
  const [opened, setOpened] = useState<OpenedEncryptionRequest | null>(null);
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
  return (
    <>
      <TitledPanel title={t('computer.title')} className="network-panel">
        {load.state === 'loading' && <LoadingLine />}
        {load.state === 'failed' && (
          <LoadFailure code={load.code} onRetry={() => setAttempt((count) => count + 1)} />
        )}
        {load.state === 'loaded' && (
          <>
            <h3>{t('computer.encryptionRequests')}</h3>
            <p>{t('computer.help')}</p>
            <CodeEntry
              words={words}
              maximumLength={load.value.requestCodeLength}
              request={(code) => openEncryptionRequest(client, load.value.open, code)}
              isLostAccess={isLostAccess}
              onAnswered={setOpened}
            />
          </>
        )}
      </TitledPanel>
      <FrontLayer open={opened !== null} label={t('computer.encryptionRequests')} onDismiss={close}>
        {opened !== null && (
          <EncryptionHelpPanel request={opened} isLostAccess={isLostAccess} onClose={close} />
        )}
      </FrontLayer>
    </>
  );
}
