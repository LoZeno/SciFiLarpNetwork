import {
  createContext,
  useCallback,
  useContext,
  useLayoutEffect,
  useMemo,
  useRef,
  useState,
  type ReactNode,
} from 'react';
import { focusHeading } from '../hud/focusPanel';
import { usePresses } from './usePresses';

interface OpenLayer {
  readonly id: string;
  readonly dismiss: () => void;
  /** What had the focus when the layer opened, and gets it back. */
  readonly opener: Element | null;
}

export interface Layers {
  /** The open panels in front, the frontmost last. */
  readonly ids: readonly string[];
  readonly isPaneOpen: boolean;
  /** Where panels in front are drawn. */
  readonly container: HTMLElement | null;
  open(layer: OpenLayer): () => void;
  /** Runs `dismiss` for a click beside a panel, unless its press began in a panel or only closed the pane. */
  dismissByClick(dismiss: () => void): void;
}

const LayersContext = createContext<Layers | null>(null);

export function useLayers(): Layers {
  const layers = useContext(LayersContext);
  if (layers === null) {
    throw new Error('Panels in front need a signed-in frame around them.');
  }
  return layers;
}

/** Whether another panel is in front of the one around, which can take no focus meanwhile. */
export const BehindContext = createContext(false);

function canTakeFocus(element: Element | null): element is HTMLElement {
  return element instanceof HTMLElement && element.isConnected && element !== document.body;
}

/** The panels open in front of the page, and where the focus goes when one closes (SPEC-58). */
export function useLayerStack(isPaneOpen: boolean, page: () => HTMLElement | null) {
  const [stack, setStack] = useState<readonly OpenLayer[]>([]);
  const [container, setContainer] = useState<HTMLElement | null>(null);
  const dismissByClick = usePresses(isPaneOpen);
  const shownStack = useRef(stack);
  const pageRef = useRef(page);
  pageRef.current = page;

  const open = useCallback((layer: OpenLayer) => {
    setStack((layers) => [...layers, layer]);
    return () => setStack((layers) => layers.filter((other) => other !== layer));
  }, []);

  useLayoutEffect(() => {
    const closed = shownStack.current.find((layer) => !stack.includes(layer));
    shownStack.current = stack;
    if (closed === undefined) {
      return;
    }
    const remaining =
      stack.length === 0
        ? pageRef.current()
        : container?.querySelector<HTMLElement>('.front-layer:not([inert])');
    if (canTakeFocus(closed.opener)) {
      closed.opener.focus({ preventScroll: true });
    } else if (remaining != null) {
      focusHeading(remaining);
    }
  }, [stack, container]);

  const layers = useMemo<Layers>(
    () => ({ ids: stack.map(({ id }) => id), isPaneOpen, container, open, dismissByClick }),
    [stack, isPaneOpen, container, open, dismissByClick],
  );
  return { layers, setContainer, dismissFront: stack.at(-1)?.dismiss };
}

export function LayersProvider({
  layers,
  children,
}: {
  readonly layers: Layers;
  readonly children: ReactNode;
}) {
  return <LayersContext value={layers}>{children}</LayersContext>;
}
