import { useEffect, useState } from 'react';
import { canAnimate } from '../hud/crtMotion';
import type { ContentBlock } from './contentBlocks';

type TextBlock = Extract<ContentBlock, { type: 'text' }>;

const decodingMs = 1800;
const stepMs = 60;
const signs = '#%&@$*+=<>/?!0123456789';

/**
 * How much of a text is decoded, from 0 to 1, while the decoding effect plays (SPEC-37); `null` when the text is just
 * there: without the effect, after it, and at once with reduced motion on.
 */
export function useDecoding(isDecoding: boolean): number | null {
  const [decoded, setDecoded] = useState<number | null>(() =>
    isDecoding && canAnimate(document.body) ? 0 : null,
  );
  const isPlaying = decoded !== null;

  useEffect(() => {
    if (!isPlaying) {
      return undefined;
    }
    const start = performance.now();
    const timer = setInterval(() => {
      const share = (performance.now() - start) / decodingMs;
      setDecoded(share < 1 ? share : null);
    }, stepMs);
    return () => clearInterval(timer);
  }, [isPlaying]);

  return decoded;
}

/** The text with everything after its decoded part scrambled; spaces stay, so words keep their length. */
export function scrambled(block: TextBlock, decoded: number): TextBlock {
  const length = block.inlines.reduce((sum, { text }) => sum + text.length, 0);
  let left = Math.floor(decoded * length);
  return {
    ...block,
    inlines: block.inlines.map((inline) => {
      const shown = inline.text.slice(0, left);
      left -= shown.length;
      return {
        ...inline,
        text: shown + inline.text.slice(shown.length).replace(/\S/g, randomSign),
      };
    }),
  };
}

function randomSign(): string {
  return signs.charAt(Math.floor(Math.random() * signs.length));
}
