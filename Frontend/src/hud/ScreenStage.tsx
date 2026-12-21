import {
  createContext,
  useContext,
  useLayoutEffect,
  useMemo,
  useRef,
  useState,
  type ReactNode,
} from 'react';
import { useLocation, type Location } from 'react-router-dom';
import { Crt, UnseenContext } from './Crt';
import { focusHeading } from './focusPanel';
import { useVisit } from './useVisit';

interface Screen {
  readonly isLeaving: boolean;
  /** Announces panels that collapse before the screen goes; returns their removal. */
  readonly addPanels: () => () => void;
  readonly onPanelsGone: () => void;
  /** Leads the focus to the panels that start to show, except on the first screen after a browser reload. */
  readonly onPanelsShown: (box: HTMLElement) => void;
}

const ScreenContext = createContext<Screen>({
  isLeaving: false,
  addPanels: () => () => undefined,
  onPanelsGone: () => undefined,
  onPanelsShown: () => undefined,
});

export function useScreen(): Screen {
  return useContext(ScreenContext);
}

/** The panels of a screen before sign-in: they beam out when it opens and collapse before it goes (SPEC-58). */
export function ScreenPanels({ children }: { readonly children: ReactNode }) {
  const { isLeaving, addPanels, onPanelsGone, onPanelsShown } = useScreen();
  useLayoutEffect(() => addPanels(), [addPanels]);
  return (
    <Crt state={isLeaving ? 'off' : 'on'} onOff={onPanelsGone} onShown={onPanelsShown}>
      {children}
    </Crt>
  );
}

function StagedScreen({
  state,
  isNewPlace,
  onGone,
  onPanelsShown,
  children,
}: {
  readonly state: 'shown' | 'leaving' | 'next';
  readonly isNewPlace: boolean;
  readonly onGone: () => void;
  readonly onPanelsShown: (box: HTMLElement) => void;
  readonly children: ReactNode;
}) {
  const isLeaving = state === 'leaving';
  const panelCount = useRef(0);
  const callbacks = useRef({ onGone, onPanelsShown });
  callbacks.current = { onGone, onPanelsShown };

  const screen = useMemo<Screen>(() => {
    const removePanels = () => {
      panelCount.current -= 1;
      if (isLeaving && panelCount.current === 0) {
        callbacks.current.onGone();
      }
    };
    return {
      isLeaving,
      addPanels: () => {
        panelCount.current += 1;
        return removePanels;
      },
      onPanelsGone: () => callbacks.current.onGone(),
      onPanelsShown: (box) => callbacks.current.onPanelsShown(box),
    };
  }, [isLeaving]);

  useLayoutEffect(() => {
    if (isLeaving && panelCount.current === 0) {
      callbacks.current.onGone();
    }
  }, [isLeaving]);

  return (
    <div className={isNewPlace ? 'screen-of-new-place' : undefined} hidden={state === 'next'}>
      <UnseenContext value={state === 'next'}>
        <ScreenContext value={screen}>{children}</ScreenContext>
      </UnseenContext>
    </div>
  );
}

/**
 * Shows one screen at a time (SPEC-58). When the address leads to another screen, the panels of the one shown collapse
 * while the next one loads unseen. A screen without `ScreenPanels` goes at once: that is how signing out leaves
 * nothing of the character behind (WEBFORM-26).
 *
 * @param screenOf Names the screen of an address; addresses of the same screen change inside it.
 * @param placeOf Names what the background belongs to: it lights up when a screen of another place opens.
 */
export function ScreenStage({
  screenOf,
  placeOf,
  children,
}: {
  readonly screenOf: (pathname: string) => string;
  readonly placeOf: (pathname: string) => string;
  readonly children: (location: Location) => ReactNode;
}) {
  const location = useLocation();
  const [last, setLast] = useState({ location, isNewPlace: false });
  const hasShownPanels = useRef(false);
  const nextScreen = screenOf(location.pathname);
  const lastScreen = screenOf(last.location.pathname);
  const isLeaving = lastScreen !== nextScreen;
  const visit = useVisit(isLeaving);
  if (!isLeaving && last.location !== location) {
    setLast({ ...last, location });
  }

  const showNext = () => {
    if (isLeaving) {
      setLast({
        location,
        isNewPlace: placeOf(last.location.pathname) !== placeOf(location.pathname),
      });
      document.documentElement.scrollTop = 0;
    }
  };
  /** A screen the player returned to is replaced, and its old panels must not lead anywhere as they go. */
  const latestShowNext = useRef(showNext);
  latestShowNext.current = showNext;
  const leadFocus = (box: HTMLElement) => {
    if (hasShownPanels.current) {
      focusHeading(box);
    }
    hasShownPanels.current = true;
  };
  const shared = { onGone: () => latestShowNext.current(), onPanelsShown: leadFocus };

  return (
    <>
      <StagedScreen
        {...shared}
        key={`${visit} ${lastScreen}`}
        state={isLeaving ? 'leaving' : 'shown'}
        isNewPlace={last.isNewPlace}
      >
        {children(isLeaving ? last.location : location)}
      </StagedScreen>
      {isLeaving && (
        <StagedScreen
          {...shared}
          key={`${visit + 1} ${nextScreen}`}
          state="next"
          isNewPlace={false}
        >
          {children(location)}
        </StagedScreen>
      )}
    </>
  );
}
