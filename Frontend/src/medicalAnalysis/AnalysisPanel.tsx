import { Fragment } from 'react';
import { LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { Fact } from '../identification/Fact';
import { LoadFailure } from '../networks/PlayerShell';
import type { AnalysisFinding } from './medicalAnalysis';
import type { ResultFailure, ShownAnalysis } from './useMedicalAnalysis';

/** A running analysis, and then what it found, in a panel in front of the code entry. */
export function AnalysisPanel({
  shown: { analysis, failure },
  onAskAgain,
  onClose,
}: {
  readonly shown: ShownAnalysis;
  readonly onAskAgain: () => void;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  const isRunning = analysis.finding === null && failure?.isFinal !== true;

  return (
    <div className="front-panel">
      <TitledPanel title={t('medicalAnalysis.medicalAnalysis')} className="network-panel">
        {failure !== null && <Failure failure={failure} onAskAgain={onAskAgain} />}
        {failure === null && analysis.finding === null && (
          <>
            <p role="status">{t('medicalAnalysis.running')}</p>
            <LoadingSign />
          </>
        )}
        {analysis.finding !== null && <Finding finding={analysis.finding} />}
        <div className="form-buttons">
          {/* One button for both, so that it keeps the keyboard focus when the result arrives. */}
          <HudButton onClick={onClose}>
            {t(isRunning ? 'medicalAnalysis.stop' : 'common.close')}
          </HudButton>
        </div>
      </TitledPanel>
    </div>
  );
}

function Failure({
  failure: { code, isFinal },
  onAskAgain,
}: {
  readonly failure: ResultFailure;
  readonly onAskAgain: () => void;
}) {
  const { t } = useLocale();
  return isFinal ? (
    <StatusMessage kind="error">
      <p>{t(errorMessageKey(code))}</p>
    </StatusMessage>
  ) : (
    <LoadFailure code={code} onRetry={onAskAgain} />
  );
}

function Finding({ finding }: { readonly finding: AnalysisFinding }) {
  const { t } = useLocale();
  if (finding.kind === 'notRecognized') {
    return <p role="status">{t('medicalAnalysis.notRecognized')}</p>;
  }
  return (
    <div role="status">
      <dl className="property-list">
        {finding.conditions.map(({ name, description }) => (
          <Fragment key={name}>
            <Fact term={t('conditions.name')}>{name}</Fact>
            {description !== '' && <Fact term={t('conditions.description')}>{description}</Fact>}
          </Fragment>
        ))}
      </dl>
    </div>
  );
}
