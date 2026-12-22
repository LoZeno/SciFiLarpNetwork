import { createContext, useContext, useRef, useState, type ReactNode } from 'react';
import { Crt } from '../hud/Crt';
import { focusHeading } from '../hud/focusPanel';
import { useScreen } from '../hud/ScreenStage';
import { useVisit } from '../hud/useVisit';

/** Set around a page or a panel in front while it collapses, so that the panels opened from it collapse with it. */
export const LeavingContext = createContext(false);

/** Whether what the component is part of is collapsing. */
export function useIsLeaving(): boolean {
  return useContext(LeavingContext);
}

/**
 * Shows one page at a time (SPEC-58). When `address` changes, the page shown collapses while the next one loads
 * unseen, and then the next one beams out. A page chosen meanwhile takes the place of the one that was loading.
 */
export function PageStage({
  address,
  children,
}: {
  readonly address: string;
  readonly children: ReactNode;
}) {
  const { onPanelsShown } = useScreen();
  const [shownAddress, setShownAddress] = useState(address);
  const shownPage = useRef(children);
  const isFirstShow = useRef(true);
  const isLeaving = shownAddress !== address;
  const visit = useVisit(isLeaving);
  if (!isLeaving) {
    shownPage.current = children;
  }

  const showNextPage = () => setShownAddress(address);
  const startPage = (box: HTMLElement) => {
    if (isFirstShow.current) {
      isFirstShow.current = false;
      onPanelsShown(box);
      return;
    }
    const region = box.closest('.page-region');
    if (region !== null) {
      region.scrollTop = 0;
    }
    focusHeading(box);
  };

  return (
    <>
      <Crt
        key={`${visit} ${shownAddress}`}
        state={isLeaving ? 'off' : 'on'}
        onOff={showNextPage}
        onShown={startPage}
      >
        <LeavingContext value={isLeaving}>{shownPage.current}</LeavingContext>
      </Crt>
      {isLeaving && (
        <Crt
          key={`${visit + 1} ${address}`}
          state="waiting"
          onOff={showNextPage}
          onShown={startPage}
        >
          <LeavingContext value={false}>{children}</LeavingContext>
        </Crt>
      )}
    </>
  );
}
