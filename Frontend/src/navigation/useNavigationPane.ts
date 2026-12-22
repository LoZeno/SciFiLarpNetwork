import {
  useEffect,
  useLayoutEffect,
  useRef,
  type FocusEvent,
  type MouseEvent,
  type PointerEvent,
} from 'react';

const openAfterMs = 100;
const closeAfterMs = 300;

/**
 * How the pane opens and closes (SPEC-58): a mouse opens it by pointing, with short delays so that passing over it
 * does not flicker; touch and keyboard open it by pressing its button.
 */
export function useNavigationPane(isOpen: boolean, setOpen: (isOpen: boolean) => void) {
  const pane = useRef<HTMLElement>(null);
  const timer = useRef<number>(undefined);
  const lastPointer = useRef('');

  function setOpenNow(next: boolean) {
    window.clearTimeout(timer.current);
    setOpen(next);
  }

  function setOpenSoon(next: boolean) {
    window.clearTimeout(timer.current);
    timer.current = window.setTimeout(() => setOpen(next), next ? openAfterMs : closeAfterMs);
  }

  useEffect(() => () => window.clearTimeout(timer.current), []);

  useLayoutEffect(() => {
    if (!isOpen && pane.current?.contains(document.activeElement)) {
      pane.current.querySelector('button')?.focus();
    }
  }, [isOpen]);

  useEffect(() => {
    if (!isOpen) {
      return undefined;
    }
    const closeFromOutside = (event: Event) => {
      if (!pane.current?.contains(event.target as Node)) {
        window.clearTimeout(timer.current);
        setOpen(false);
      }
    };
    document.addEventListener('pointerdown', closeFromOutside);
    return () => document.removeEventListener('pointerdown', closeFromOutside);
  }, [isOpen, setOpen]);

  return {
    close: () => setOpenNow(false),
    pressButton: (event: MouseEvent) => {
      const isMousePress = event.detail > 0 && lastPointer.current === 'mouse';
      setOpenNow(isMousePress || !isOpen);
    },
    paneProps: {
      ref: pane,
      onPointerEnter: (event: PointerEvent) => {
        if (event.pointerType === 'mouse') {
          setOpenSoon(true);
        }
      },
      onPointerLeave: (event: PointerEvent) => {
        if (event.pointerType === 'mouse') {
          setOpenSoon(false);
        }
      },
      onPointerDown: (event: PointerEvent) => {
        lastPointer.current = event.pointerType;
      },
      onBlur: (event: FocusEvent) => {
        if (event.relatedTarget !== null && !pane.current?.contains(event.relatedTarget)) {
          setOpenNow(false);
        }
      },
    },
  };
}
