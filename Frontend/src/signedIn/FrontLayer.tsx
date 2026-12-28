import {
  useId,
  useLayoutEffect,
  useRef,
  useState,
  type MouseEvent,
  type ReactNode,
  type RefObject,
} from 'react';
import { createPortal } from 'react-dom';
import { Crt } from '../hud/Crt';
import { focusPanel } from '../hud/focusPanel';
import { BehindContext, useLayers } from './layers';
import { LeavingContext, useIsLeaving } from './PageStage';

interface FrontLayerProps {
  /** Names the panel for screen readers. */
  readonly label: string;
  /** `question` is a small panel for a question about what is behind it. */
  readonly size?: 'panel' | 'question';
  /** Called when the player presses Escape, or clicks what is behind the panel. */
  readonly onDismiss: () => void;
  readonly children: ReactNode;
}

/**
 * A panel in front of the page, which is dimmed and out of reach meanwhile (SPEC-58). It collapses when `open` goes
 * off, still showing its last children, or together with the page or panel it was opened from.
 */
export function FrontLayer({
  open,
  children,
  ...layer
}: FrontLayerProps & { readonly open: boolean }) {
  const isLeaving = useIsLeaving();
  const [mounted, setMounted] = useState(open);
  const lastChildren = useRef(children);
  if (open) {
    lastChildren.current = children;
  }
  if (open && !mounted) {
    setMounted(true);
  }
  return mounted ? (
    <MountedLayer {...layer} open={open && !isLeaving} onClosed={() => setMounted(false)}>
      {lastChildren.current}
    </MountedLayer>
  ) : null;
}

/** What has the focus when the panel opens; read before the panel's own content takes it. */
function useOpener(open: boolean): RefObject<Element | null> {
  const opener = useRef<Element | null>(null);
  const wasOpen = useRef(false);
  if (open && !wasOpen.current) {
    opener.current = document.activeElement;
  }
  wasOpen.current = open;
  return opener;
}

/** React also passes on clicks in a panel opened from this one, which is not inside it on the page. */
function isAroundPanel({ target, currentTarget }: MouseEvent): boolean {
  return (
    target instanceof Element && currentTarget.contains(target) && !target.closest('.crt-tube')
  );
}

function MountedLayer({
  label,
  size = 'panel',
  open,
  onDismiss,
  onClosed,
  children,
}: FrontLayerProps & { readonly open: boolean; readonly onClosed: () => void }) {
  const id = useId();
  const { ids, isPaneOpen, container, open: openLayer, dismissByClick } = useLayers();
  const dismiss = useRef(onDismiss);
  dismiss.current = onDismiss;
  const opener = useOpener(open);
  const isFront = ids.at(-1) === id;
  const isBehind = ids.includes(id) && !isFront;
  const isDimmed = isBehind || (isFront && isPaneOpen);

  useLayoutEffect(
    () =>
      open
        ? openLayer({ id, dismiss: () => dismiss.current(), opener: opener.current })
        : undefined,
    [id, open, openLayer, opener],
  );

  if (container === null) {
    return null;
  }

  return createPortal(
    <div
      className={`front-layer front-layer-${size}${isDimmed ? ' dimmed' : ''}`}
      role="dialog"
      aria-label={label}
      aria-hidden={isBehind || !open || undefined}
      inert={isBehind || !open}
      onClick={(event) => {
        if (isAroundPanel(event)) {
          dismissByClick(() => dismiss.current());
        }
      }}
    >
      <Crt state={open ? 'on' : 'off'} quick onShown={focusPanel} onOff={onClosed}>
        <LeavingContext value={!open}>
          <BehindContext value={isBehind}>{children}</BehindContext>
        </LeavingContext>
      </Crt>
    </div>,
    container,
  );
}
