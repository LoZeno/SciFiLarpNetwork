import {
  createContext,
  useCallback,
  useContext,
  useLayoutEffect,
  useRef,
  useState,
  type ReactNode,
} from 'react';
import { useLocale } from '../i18n/LocaleProvider';
import { switchOff, switchOn, type CrtParts } from './crtMotion';

/** `waiting` content is mounted, so that it loads, but not shown. */
export type CrtState = 'waiting' | 'on' | 'off';

type StartLoading = () => () => void;

const LoadingContext = createContext<StartLoading>(() => () => undefined);

/** Set around a screen that is not shown yet: its panels beam out once it is. */
export const UnseenContext = createContext(false);

/**
 * A box of panels that beams out from a line when it is on and has loaded, and collapses into one when it goes off
 * (SPEC-58). While a `LoadingLine` is inside, nothing beams out: the line is all there is to see.
 *
 * @param onShown Receives the box each time its panels start to show.
 * @param onOff Called once the panels have collapsed.
 */
export function Crt({
  state,
  quick = false,
  className,
  onShown,
  onOff,
  children,
}: {
  readonly state: CrtState;
  readonly quick?: boolean;
  readonly className?: string;
  readonly onShown?: (box: HTMLElement) => void;
  readonly onOff?: () => void;
  readonly children: ReactNode;
}) {
  const isUnseen = useContext(UnseenContext);
  const tube = useRef<HTMLDivElement>(null);
  const line = useRef<HTMLSpanElement>(null);
  const loadingCount = useRef(0);
  const [loading, setLoading] = useState(false);
  const callbacks = useRef({ onShown, onOff });
  callbacks.current = { onShown, onOff };

  const startLoading = useCallback<StartLoading>(() => {
    const count = (change: number) => {
      loadingCount.current += change;
      setLoading(loadingCount.current > 0);
    };
    count(1);
    return () => count(-1);
  }, []);

  useLayoutEffect(() => {
    const parts: CrtParts = { tube: tube.current!, line: line.current! };
    const isLoading = loadingCount.current > 0;
    if (state === 'off') {
      const finish = () => callbacks.current.onOff?.();
      if (isLoading || isUnseen) {
        finish();
        return undefined;
      }
      return switchOff(parts, quick, finish);
    }
    if (state === 'waiting' || isUnseen || isLoading) {
      return undefined;
    }
    const cancel = switchOn(parts, quick);
    callbacks.current.onShown?.(parts.tube);
    return cancel;
  }, [state, isUnseen, loading, quick]);

  return (
    <LoadingContext value={startLoading}>
      <div
        className={className === undefined ? 'crt' : `crt ${className}`}
        hidden={state === 'waiting'}
        inert={state === 'off'}
      >
        <div ref={tube} className="crt-tube">
          {children}
        </div>
        <span ref={line} className="crt-line" aria-hidden="true" />
      </div>
    </LoadingContext>
  );
}

/** The pulsing line of `LoadingLine`, beside something that stays in view meanwhile, such as a form being saved. */
export function LoadingSign() {
  return (
    <div className="loading-sign" role="status" aria-live="polite">
      <LoadingBeam />
    </div>
  );
}

function LoadingBeam() {
  const { t } = useLocale();
  return (
    <>
      <span className="loading-line-beam" aria-hidden="true" />
      <span className="loading-line-text">{t('common.loading')}</span>
    </>
  );
}

/** The loading sign inside a `Crt`: a short pulsing line, named for screen readers. */
export function LoadingLine() {
  const startLoading = useContext(LoadingContext);
  useLayoutEffect(() => startLoading(), [startLoading]);
  return (
    <div className="loading-line hud-frame" role="status" aria-live="polite">
      <LoadingBeam />
    </div>
  );
}
