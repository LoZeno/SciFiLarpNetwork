import { useEffect, useRef, useState } from 'react';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import type { ContentBlock } from './contentBlocks';

export const previewDelay = 400;

/** Asks the server for the block tree of a text, saving nothing. */
export type RequestPreview = (text: string) => Promise<readonly ContentBlock[]>;

export type ContentPreview =
  | { readonly state: 'shown'; readonly blocks: readonly ContentBlock[] }
  | { readonly state: 'failed'; readonly code: string };

const empty: ContentPreview = { state: 'shown', blocks: [] };

/**
 * The preview of the text being written. It asks `previewDelay` ms after typing stops, keeps one request in flight, and
 * drops an answer for a text that has since changed, so it always ends on the latest text.
 */
export function useContentPreview(text: string, request: RequestPreview): ContentPreview {
  const [preview, setPreview] = useState<ContentPreview>(empty);
  const requestRef = useRef(request);
  requestRef.current = request;
  const latestText = useRef<string | null>(null);
  /** The text whose typing pause is over and that was not asked for yet. */
  const dueText = useRef<string | null>(null);
  const inFlight = useRef(false);

  useEffect(() => {
    latestText.current = text;
    dueText.current = null;
    if (text.trim() === '') {
      setPreview(empty);
      return undefined;
    }

    async function askForDueText() {
      while (dueText.current !== null && !inFlight.current) {
        const asked = dueText.current;
        dueText.current = null;
        inFlight.current = true;
        const answer = await answerFor(requestRef.current, asked);
        inFlight.current = false;
        if (latestText.current === asked) {
          setPreview(answer);
        }
      }
    }

    const timer = setTimeout(() => {
      dueText.current = text;
      void askForDueText();
    }, previewDelay);
    return () => clearTimeout(timer);
  }, [text]);

  useEffect(
    () => () => {
      latestText.current = null;
      dueText.current = null;
    },
    [],
  );

  return preview;
}

async function answerFor(request: RequestPreview, text: string): Promise<ContentPreview> {
  try {
    return { state: 'shown', blocks: await request(text) };
  } catch (error: unknown) {
    return { state: 'failed', code: errorCodeOf(error) };
  }
}
