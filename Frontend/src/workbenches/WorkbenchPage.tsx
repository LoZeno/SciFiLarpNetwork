import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { useLoad } from '../api/useLoad';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine, LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey, type MessageKey } from '../i18n/messages';
import { LoadFailure } from '../networks/PlayerShell';
import { CodeEntry } from '../scanning/CodeEntry';
import { FrontLayer } from '../signedIn/FrontLayer';
import { useSessionState } from '../signedIn/sessionMemory';
import { useSignedInCharacter } from '../signedIn/signedInCharacter';
import { useLostAccess } from '../signedIn/useLostAccess';
import { AttemptPanel } from './AttemptPanel';
import { BenchList } from './BenchList';
import { myProductsAddress, type MyProductsState } from './characterProducts';
import { useWorkbenchAttempt } from './useWorkbenchAttempt';
import { loadWorkbench, readBenchCard, type BenchCard } from './workbench';

/** What sets one workbench apart from the others; they share everything else. */
export interface WorkbenchKind {
  /** The relation the session links the workbench by. */
  readonly relation: string;
  readonly title: MessageKey;
}

const words = {
  scan: 'workbenches.scanCard',
  type: 'workbenches.typeCode',
  field: 'cardIdentification.code',
  submit: 'workbenches.addCard',
} as const;

/** Makes products from scanned cards at one workbench, while the session offers it to the character (WEBFORM-23). */
export function WorkbenchPage({ kind }: { readonly kind: WorkbenchKind }) {
  const { t } = useLocale();
  const { links, networkCode } = useSignedInCharacter();
  const linked = links.find(({ rel }) => rel.includes(kind.relation))?.href;
  const href = useRef(linked);
  href.current ??= linked;
  return href.current === undefined ? (
    <StatusMessage kind="error">
      <p>{t('errors.notFound')}</p>
    </StatusMessage>
  ) : (
    <OpenWorkbench kind={kind} href={href.current} networkCode={networkCode} />
  );
}

function OpenWorkbench({
  kind,
  href,
  networkCode,
}: {
  readonly kind: WorkbenchKind;
  readonly href: string;
  readonly networkCode: string;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const isLostAccess = useLostAccess(networkCode);
  const [loadAttempt, setLoadAttempt] = useState(0);
  const load = useLoad(() => loadWorkbench(client, href), loadAttempt);
  const failedCode = load.state === 'failed' ? load.code : null;
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;

  useEffect(() => {
    if (failedCode !== null) {
      isLostAccessRef.current(failedCode);
    }
  }, [failedCode]);

  // In the session's memory, so a look at My products does not cost the player the scanned cards.
  const [bench, setBench] = useSessionState<readonly BenchCard[]>(
    `workbenches.bench ${kind.relation}`,
    () => [],
  );
  const [isReading, setIsReading] = useState(false);
  const attempt = useWorkbenchAttempt(client, setBench, isLostAccess);
  const { shown, isStarting, startFailure, clearStartFailure, askAgain, close } = attempt;

  function changeBench(next: readonly BenchCard[]) {
    clearStartFailure();
    setBench(next);
  }

  const failureUsesUpCards =
    attempt.wasToldOfUsingUp || (load.state === 'loaded' && load.value.failureUsesUpCards);
  const title = t(kind.title);
  const productsState: MyProductsState | undefined =
    load.state === 'loaded' ? { productsHref: load.value.productsHref } : undefined;
  return (
    <>
      <TitledPanel title={title} className="network-panel">
        {load.state === 'loading' && <LoadingLine />}
        {load.state === 'failed' && (
          <LoadFailure code={load.code} onRetry={() => setLoadAttempt((count) => count + 1)} />
        )}
        {load.state === 'loaded' && (
          <>
            {bench.length < load.value.maximumCards ? (
              <CodeEntry
                words={words}
                request={async (code) => {
                  setIsReading(true);
                  try {
                    return await readBenchCard(client, load.value, code, bench);
                  } finally {
                    setIsReading(false);
                  }
                }}
                isLostAccess={isLostAccess}
                onAnswered={(card) => changeBench([...bench, card])}
              />
            ) : (
              <p role="status">{t('workbenches.benchFull')}</p>
            )}
            {startFailure !== null && (
              <StatusMessage kind="error">
                <p>{t(errorMessageKey(startFailure))}</p>
              </StatusMessage>
            )}
            <BenchList bench={bench} disabled={isStarting} onChange={changeBench} />
            {failureUsesUpCards && (
              <StatusMessage kind="warning">
                <p>{t('workbenches.failureUsesUpCards')}</p>
              </StatusMessage>
            )}
            <div className="form-buttons">
              <HudButton
                variant="main"
                // A card still being read would be missing from the mix, which can cost the player the others.
                disabled={bench.length === 0 || isStarting || isReading}
                onClick={() => void attempt.start(load.value, bench, failureUsesUpCards)}
              >
                {t('workbenches.make')}
              </HudButton>
              <HudButton
                disabled={bench.length === 0 || isStarting}
                onClick={() => changeBench([])}
              >
                {t('workbenches.reset')}
              </HudButton>
              <span className="hud-glow">
                <Link
                  className="button button-secondary workbench-link"
                  to={myProductsAddress(networkCode)}
                  state={productsState}
                >
                  {t('workbenches.myProducts')}
                </Link>
              </span>
            </div>
            {isStarting && <LoadingSign />}
          </>
        )}
      </TitledPanel>
      <FrontLayer open={shown !== null} label={title} onDismiss={close}>
        {shown !== null && (
          <AttemptPanel title={title} shown={shown} onAskAgain={askAgain} onClose={close} />
        )}
      </FrontLayer>
    </>
  );
}
