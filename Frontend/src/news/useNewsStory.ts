import { useEffect, useRef, useState } from 'react';
import type { ApiClient } from '../api/client';
import { useLoad } from '../api/useLoad';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import {
  loadNewsStory,
  markStoryRead,
  retryAfterFailureSeconds,
  type Headline,
  type NewsStory,
} from './newsFeed';

export interface NewsStoryState {
  /** The story as last read, which stays while it is read again and after it ended. */
  readonly story: NewsStory | null;
  /** Why the story could not be read, when there is none to show. */
  readonly failure: string | null;
  readonly retry: () => void;
}

/**
 * The open story, marked read once it is shown. It is read again when the feed lists it unread, in a newer version, or
 * flagged as fake or no longer so. The player then sees an edit before that counts as read, also when another device of
 * the character read it first. What failed, the read or the mark, is tried again with the feed and after a wait, while
 * the feed lists the story.
 * @param headline The story's headline in the feed as last read; `undefined` when the feed does not list it.
 * @param onRead The story was marked read, so the unread count changed.
 */
export function useNewsStory(
  client: ApiClient,
  href: string,
  headline: Headline | undefined,
  isLostAccess: (code: string) => boolean,
  onRead: () => void,
): NewsStoryState {
  const [rereads, setRereads] = useState(0);
  const attempts = useRef({ key: `${href} ${rereads}`, count: 0 });
  const key = `${href} ${rereads}`;
  if (attempts.current.key !== key) {
    attempts.current = { key, count: attempts.current.count + 1 };
  }
  const load = useLoad(() => loadNewsStory(client, href), attempts.current.count);
  const last = useRef<{ readonly href: string; readonly story: NewsStory } | null>(null);
  if (load.state === 'loaded') {
    last.current = { href, story: load.value };
  }
  const story = last.current?.href === href ? last.current.story : null;
  const failedCode = load.state === 'failed' ? load.code : null;
  const unread = load.state === 'loaded' && !load.value.isRead ? load.value : null;
  const [unmarked, setUnmarked] = useState<NewsStory | null>(null);
  const isOutdated =
    story !== null &&
    headline !== undefined &&
    (headline.version > story.version || headline.isFlaggedAsFake !== story.isFlaggedAsFake);
  const needsRetry =
    headline !== undefined && (failedCode !== null || (unread !== null && unread === unmarked));
  const latest = useRef({ isLostAccess, onRead, hasStory: false, hasFailed: false });
  latest.current = {
    isLostAccess,
    onRead,
    hasStory: story !== null,
    hasFailed: failedCode !== null,
  };

  useEffect(() => {
    if (failedCode !== null) {
      latest.current.isLostAccess(failedCode);
    }
  }, [failedCode]);

  useEffect(() => {
    const { hasStory, hasFailed } = latest.current;
    if (headline !== undefined && (hasFailed || (hasStory && !headline.isRead))) {
      setRereads((count) => count + 1);
    }
  }, [headline]);

  useEffect(() => {
    if (isOutdated) {
      setRereads((count) => count + 1);
    }
  }, [headline, isOutdated]);

  useEffect(() => {
    if (!needsRetry) {
      return undefined;
    }
    const timer = setTimeout(
      () => setRereads((count) => count + 1),
      retryAfterFailureSeconds * 1000,
    );
    return () => clearTimeout(timer);
  }, [needsRetry]);

  useEffect(() => {
    if (unread === null) {
      return;
    }
    markStoryRead(client, unread).then(
      () => latest.current.onRead(),
      (error: unknown) => {
        setUnmarked(unread);
        latest.current.isLostAccess(errorCodeOf(error));
      },
    );
  }, [client, unread]);

  return {
    story,
    failure: story === null ? failedCode : null,
    retry: () => setRereads((count) => count + 1),
  };
}
