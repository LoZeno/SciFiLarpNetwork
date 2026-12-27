import { useEffect, useRef, useState } from 'react';
import { medicalAnalysisRelation } from '../api/siren';
import { useLoad } from '../api/useLoad';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine } from '../hud/Crt';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';
import { CodeEntry } from '../scanning/CodeEntry';
import { FrontLayer } from '../signedIn/FrontLayer';
import { useSignedInCharacter } from '../signedIn/signedInCharacter';
import { useLostAccess } from '../signedIn/useLostAccess';
import { useWaitedResult } from '../waiting/useWaitedResult';
import { AnalysisPanel } from './AnalysisPanel';
import { loadMedicalAnalysisScreen, readAnalysis, startAnalysis } from './medicalAnalysis';

const words = {
  scan: 'medicalAnalysis.scan',
  type: 'medicalAnalysis.typeCode',
  field: 'medicalAnalysis.sampleCode',
  submit: 'medicalAnalysis.analyse',
} as const;

/**
 * Analyses samples, typed by their code (WEBFORM-06) or scanned (WEBFORM-07), while the session offers it to the
 * character. A character's card prints no code to type, so the scanner has a field for a scanner that works as a keyboard.
 */
export function MedicalAnalysisPage() {
  const { t } = useLocale();
  const { links, networkCode } = useSignedInCharacter();
  const linked = links.find(({ rel }) => rel.includes(medicalAnalysisRelation))?.href;
  const href = useRef(linked);
  href.current ??= linked;
  return href.current === undefined ? (
    <StatusMessage kind="error">
      <p>{t('errors.notFound')}</p>
    </StatusMessage>
  ) : (
    <SampleAnalysis href={href.current} networkCode={networkCode} />
  );
}

function SampleAnalysis({
  href,
  networkCode,
}: {
  readonly href: string;
  readonly networkCode: string;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const isLostAccess = useLostAccess(networkCode);
  const [attempt, setAttempt] = useState(0);
  const load = useLoad(() => loadMedicalAnalysisScreen(client, href), attempt);
  const failedCode = load.state === 'failed' ? load.code : null;
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;

  useEffect(() => {
    if (failedCode !== null) {
      isLostAccessRef.current(failedCode);
    }
  }, [failedCode]);

  const { shown, start, show, askAgain, close } = useWaitedResult(
    client,
    readAnalysis,
    isLostAccess,
  );
  const title = t('medicalAnalysis.medicalAnalysis');
  return (
    <>
      <TitledPanel title={title} className="network-panel">
        {load.state === 'loading' && <LoadingLine />}
        {load.state === 'failed' && (
          <LoadFailure code={load.code} onRetry={() => setAttempt((count) => count + 1)} />
        )}
        {load.state === 'loaded' && (
          <CodeEntry
            words={words}
            maximumLength={load.value.maximumCodeLength}
            scannerField="scannerInput"
            request={(code, source) =>
              start(code, source, (request) => startAnalysis(client, load.value, request))
            }
            isLostAccess={isLostAccess}
            onAnswered={show}
          />
        )}
      </TitledPanel>
      <FrontLayer open={shown !== null} label={title} onDismiss={close}>
        {shown !== null && <AnalysisPanel shown={shown} onAskAgain={askAgain} onClose={close} />}
      </FrontLayer>
    </>
  );
}
