import { useCallback, useEffect, useRef } from 'react';

interface Press {
  /** It began in a panel in front, or while the pane was open, so its click closes no panel. */
  readonly keepsPanels: boolean;
  /** A tap that closes the pane, so what is under the finger must not react. */
  readonly onlyClosesPane: boolean;
}

function startsIn(target: EventTarget | null, selector: string): boolean {
  return target instanceof Element && target.closest(selector) !== null;
}

function readPress({ target, pointerType }: PointerEvent, isPaneOpen: boolean): Press {
  return {
    keepsPanels: isPaneOpen || startsIn(target, '.front-layer .crt-tube'),
    onlyClosesPane:
      isPaneOpen && pointerType !== 'mouse' && !startsIn(target, '.navigation-pane, .network-bar'),
  };
}

/**
 * Remembers how the last press began, because its click can land elsewhere and comes after the pane has closed
 * (SPEC-58). It listens on the document: React passes the events of a panel in front along the components, which may
 * not lead through the frame. A mouse may press what it points at, because the pane closes by itself when it leaves.
 *
 * @returns Runs `dismiss` for a click beside a panel, unless its press keeps the panels.
 */
export function usePresses(isPaneOpen: boolean): (dismiss: () => void) => void {
  const press = useRef<Press>({ keepsPanels: false, onlyClosesPane: false });
  const isPaneOpenRef = useRef(isPaneOpen);
  isPaneOpenRef.current = isPaneOpen;

  useEffect(() => {
    const notePress = (event: PointerEvent) => {
      press.current = readPress(event, isPaneOpenRef.current);
    };
    const holdBack = (event: MouseEvent) => {
      const isFromKeyboard = event.detail === 0;
      if (press.current.onlyClosesPane && !isFromKeyboard) {
        event.preventDefault();
        event.stopPropagation();
      }
    };
    document.addEventListener('pointerdown', notePress, true);
    document.addEventListener('mousedown', holdBack, true);
    document.addEventListener('click', holdBack, true);
    return () => {
      document.removeEventListener('pointerdown', notePress, true);
      document.removeEventListener('mousedown', holdBack, true);
      document.removeEventListener('click', holdBack, true);
    };
  }, []);

  return useCallback((dismiss) => {
    if (!press.current.keepsPanels) {
      dismiss();
    }
  }, []);
}
