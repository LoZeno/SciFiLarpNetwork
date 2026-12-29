import type { ReactNode } from 'react';
import type { SetSessionState } from '../signedIn/sessionMemory';
import { datapadNoLongerWorksCode } from '../datapads/datapads';
import type { OpenedDatapadView } from '../datapads/openedDatapadView';
import { ReadOnlyMark } from '../datapads/ReadOnlyMark';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';
import { CodeEntry } from '../scanning/CodeEntry';
import type { ComputerDatapad, OpenComputerDatapad } from './useComputerDatapad';

const words = {
  scan: 'datapadReader.scan',
  type: 'networkSignIn.typeCode',
  field: 'datapads.accessCode',
  submit: 'datapadReader.open',
} as const;

/** A section of the Computer screen that opens a datapad by its card or access code, then shows it. */
export function ComputerDatapadSection<T extends ComputerDatapad>({
  title,
  help,
  notice,
  opened,
  maximumCodeLength,
  request,
  isLostAccess,
  children,
}: {
  readonly title: string;
  readonly help: string;
  /** Shown under the title, whether a datapad is open or not. */
  readonly notice?: ReactNode;
  readonly opened: OpenComputerDatapad<T>;
  readonly maximumCodeLength: number | undefined;
  readonly request: (code: string) => Promise<T>;
  readonly isLostAccess: (code: string) => boolean;
  readonly children: (
    datapad: T,
    view: OpenedDatapadView,
    setView: SetSessionState<OpenedDatapadView | null>,
  ) => ReactNode;
}) {
  const { t } = useLocale();
  const { view, setView, datapad, load, hasStopped, heading, show, putAway, readAgain } = opened;
  return (
    <section className="hud-stack" aria-label={title}>
      <h3>{title}</h3>
      {notice}
      {view === null ? (
        <>
          <p>{help}</p>
          <CodeEntry
            words={words}
            maximumLength={maximumCodeLength}
            firstFailure={hasStopped ? datapadNoLongerWorksCode : null}
            request={request}
            isLostAccess={isLostAccess}
            onAnswered={show}
          />
        </>
      ) : (
        <>
          {load.state === 'failed' ? (
            <LoadFailure code={load.code} onRetry={readAgain} />
          ) : datapad === null ? (
            <LoadingLine />
          ) : (
            <>
              <h4 ref={heading}>{datapad.name}</h4>
              <ReadOnlyMark datapad={datapad} />
              {children(datapad, view, setView)}
            </>
          )}
          <HudButton onClick={putAway}>{t('datapadReader.openAnother')}</HudButton>
        </>
      )}
    </section>
  );
}
