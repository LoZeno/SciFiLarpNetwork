import { useCallback, useLayoutEffect, useRef } from 'react';
import { animate } from './animate';
import { canAnimate } from './crtMotion';
import { focusPanel } from './focusPanel';
import { growFrom, growTiming } from './growFrom';

function frameIn(box: HTMLElement | null): HTMLElement | null {
  return box?.querySelector<HTMLElement>('.hud-panel-frame') ?? null;
}

function resize(frame: HTMLElement, fromHeight: number): void {
  growFrom(frame, fromHeight);
  const panel = frame.querySelector('.hud-panel');
  if (panel !== null && canAnimate(panel)) {
    animate(panel, [{ opacity: 0.2 }, { opacity: 1 }], growTiming);
  }
}

/**
 * Lets the panel in `box` grow or shrink into another one in its place, rather than being swapped for it (SPEC-58).
 * Call `rememberHeight` before the change; when `shown` then changes, the new panel starts from that height and takes
 * the focus.
 */
export function usePanelResize(shown: unknown) {
  const box = useRef<HTMLDivElement>(null);
  const lastHeight = useRef<number | null>(null);

  const rememberHeight = useCallback(() => {
    lastHeight.current = frameIn(box.current)?.offsetHeight ?? null;
  }, []);

  useLayoutEffect(() => {
    const frame = frameIn(box.current);
    if (lastHeight.current !== null && box.current !== null && frame !== null) {
      resize(frame, lastHeight.current);
      focusPanel(box.current);
    }
    lastHeight.current = null;
  }, [shown]);

  return { box, rememberHeight };
}
