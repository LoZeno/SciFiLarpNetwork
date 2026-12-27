import { Fragment } from 'react';
import { LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { Fact } from '../identification/Fact';
import { ResultFailureMessage } from '../waiting/ResultFailureMessage';
import type { ShownRun } from '../waiting/useWaitedResult';
import type { AnalysisFinding, MedicalAnalysis } from './medicalAnalysis';

/** A running analysis, and then what it found, in a panel in front of the code entry. */
export function AnalysisPanel({
  shown: { run: analysis, failure },
  onAskAgain,
  onClose,
}: {
  readonly shown: ShownRun<MedicalAnalysis>;
  readonly onAskAgain: () => void;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  const isRunning = analysis.finding === null && failure?.isFinal !== true;

  return (
    <div className="front-panel">
      <TitledPanel title={t('medicalAnalysis.medicalAnalysis')} className="network-panel">
        {failure !== null && <ResultFailureMessage failure={failure} onAskAgain={onAskAgain} />}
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

function Finding({ finding }: { readonly finding: AnalysisFinding }) {
  const { t } = useLocale();
  if (finding.kind !== 'conditions') {
    return <p role="status">{t(`medicalAnalysis.${finding.kind}`)}</p>;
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
