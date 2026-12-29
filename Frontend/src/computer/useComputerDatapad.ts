import { useEffect, useRef, useState, type RefObject } from 'react';
import { useLoad, type Load } from '../api/useLoad';
import { datapadNoLongerWorksCode, type DatapadTree } from '../datapads/datapads';
import { firstView, type OpenedDatapadView } from '../datapads/openedDatapadView';
import { focusQuietly } from '../hud/focusPanel';
import { useSessionState, type SetSessionState } from '../signedIn/sessionMemory';

/** A datapad as a section of the Computer screen shows it. */
export interface ComputerDatapad extends DatapadTree {
  readonly href: string;
}

/** The datapad open in a section, and how the player left its tree. */
export interface OpenComputerDatapad<T extends ComputerDatapad> {
  /** `null` while no datapad is open. */
  readonly view: OpenedDatapadView | null;
  readonly setView: SetSessionState<OpenedDatapadView | null>;
  /** The datapad as last read, also while it is read again; `null` until it is read. */
  readonly datapad: T | null;
  readonly load: Load<T | null>;
  /** Whether the last datapad was put away because it no longer works. */
  readonly hasStopped: boolean;
  readonly heading: RefObject<HTMLHeadingElement | null>;
  readonly show: (opened: T) => void;
  readonly putAway: () => void;
  readonly readAgain: () => void;
}

/**
 * The datapad a section of the Computer screen has open. It stays there for the session, so the player finds it again
 * after another page.
 * @param memoryKey Where the session keeps it.
 * @param changes Counts what the player did in any section; the datapad is read again after each.
 */
export function useComputerDatapad<T extends ComputerDatapad>({
  memoryKey,
  changes,
  read,
  isLostAccess,
}: {
  readonly memoryKey: string;
  readonly changes: number;
  readonly read: (href: string) => Promise<T>;
  readonly isLostAccess: (code: string) => boolean;
}): OpenComputerDatapad<T> {
  const [view, setView] = useSessionState<OpenedDatapadView | null>(memoryKey, () => null);
  const [hasStopped, setHasStopped] = useState(false);
  const [attempt, setAttempt] = useState(0);
  const last = useRef<T | null>(null);
  /** The datapad as the server sent it when it was opened, so it is not read twice. */
  const answered = useRef<T | null>(null);
  const heading = useRef<HTMLHeadingElement>(null);
  const load = useLoad(async () => {
    const fresh = answered.current;
    answered.current = null;
    if (view === null || fresh?.href === view.href) {
      return fresh;
    }
    return read(view.href);
  }, attempt + changes);
  if (load.state === 'loaded') {
    last.current = load.value;
  }
  const datapad = view !== null && last.current?.href === view.href ? last.current : null;
  const failedCode = load.state === 'failed' ? load.code : null;
  const readAgain = () => setAttempt((count) => count + 1);

  function onFailed(code: string) {
    if (code === datapadNoLongerWorksCode) {
      setHasStopped(true);
      setView(null);
    } else {
      isLostAccess(code);
    }
  }

  const onFailedRef = useRef(onFailed);
  onFailedRef.current = onFailed;

  useEffect(() => {
    if (failedCode !== null) {
      onFailedRef.current(failedCode);
    }
  }, [failedCode]);

  // The tree takes the place of the button that opened it, so without this the keyboard focus would be lost.
  const wasOpen = useRef(view !== null);
  useEffect(() => {
    if (datapad !== null && !wasOpen.current && heading.current !== null) {
      focusQuietly(heading.current);
    }
    wasOpen.current = view !== null;
  }, [datapad, view]);

  return {
    view,
    setView,
    datapad,
    load,
    hasStopped,
    heading,
    show(opened) {
      answered.current = opened;
      last.current = opened;
      setHasStopped(false);
      setView(firstView(opened.href));
      readAgain();
    },
    putAway() {
      setHasStopped(false);
      setView(null);
    },
    readAgain,
  };
}
