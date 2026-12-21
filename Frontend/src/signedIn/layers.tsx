import {
  createContext,
  useCallback,
  useContext,
  useLayoutEffect,
  useMemo,
  useRef,
  useState,
  type PointerEvent,
  type ReactNode,
} from 'react';
import { focusHeading } from '../hud/focusPanel';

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

function canTakeFocus(element: Element | null): element is HTMLElement {
  return element instanceof HTMLElement && element.isConnected && element !== document.body;
}

function isInPanelInFront(target: EventTarget): boolean {
  return target instanceof Element && target.closest('.front-layer .crt-tube') !== null;
}

/** The panels open in front of the page, and where the focus goes when one closes (SPEC-58). */
export function useLayerStack(isPaneOpen: boolean, page: () => HTMLElement | null) {
  const [stack, setStack] = useState<readonly OpenLayer[]>([]);
  const [container, setContainer] = useState<HTMLElement | null>(null);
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
    const pageElement = pageRef.current();
    if (canTakeFocus(closed.opener)) {
      closed.opener.focus({ preventScroll: true });
    } else if (stack.length === 0 && pageElement !== null) {
      focusHeading(pageElement);
    }
  }, [stack]);

  const keepsLayers = useRef(false);
  const notePress = ({ target }: PointerEvent) => {
    keepsLayers.current = isPaneOpen || isInPanelInFront(target);
  };
  const dismissByClick = useCallback((dismiss: () => void) => {
    if (!keepsLayers.current) {
      dismiss();
    }
  }, []);

  const layers = useMemo<Layers>(
    () => ({ ids: stack.map(({ id }) => id), isPaneOpen, container, open, dismissByClick }),
    [stack, isPaneOpen, container, open, dismissByClick],
  );
  return { layers, setContainer, notePress, dismissFront: stack.at(-1)?.dismiss };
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
