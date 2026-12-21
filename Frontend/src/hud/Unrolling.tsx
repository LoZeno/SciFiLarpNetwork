import { useLayoutEffect, useRef, type ReactNode } from 'react';
import { growFrom } from './growFrom';

/**
 * A part of a panel whose content is swapped, such as a button for the fields it opens. Each time `shown` changes, the
 * part unrolls or shrinks to its new height, and the panel's edge moves along (SPEC-58).
 */
export function Unrolling({
  shown,
  children,
}: {
  readonly shown: unknown;
  readonly children: ReactNode;
}) {
  const box = useRef<HTMLDivElement>(null);
  const lastShown = useRef(shown);
  const heightBefore = lastShown.current === shown ? null : (box.current?.offsetHeight ?? null);

  useLayoutEffect(() => {
    lastShown.current = shown;
    if (box.current !== null && heightBefore !== null) {
      growFrom(box.current, heightBefore);
    }
  }, [shown, heightBefore]);

  return (
    <div ref={box} className="hud-stack">
      {children}
    </div>
  );
}
