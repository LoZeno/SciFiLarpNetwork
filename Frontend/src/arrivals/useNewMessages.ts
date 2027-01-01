import { useEffect, useRef, useState } from 'react';
import type { ApiClient } from '../api/client';
import { useLiveSignal } from '../liveUpdates/LiveSignals';
import { loadMailbox, loadMessagePage } from '../mailbox/mailbox';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import type { NewArrivals } from './newArrivals';
import { allRead, countNewMessages, readInboxTop, type InboxTop } from './newMessages';
import { useBaseline } from './useBaseline';

const retryAfterFailureMs = 30_000;
const noInboxCode = 'errors.noSenderInbox';

/**
 * The messages that came in since the page frame opened or `reset`, and are still unread. The inbox is read again on
 * each live signal. A read that failed keeps the last count and is tried again later; an inbox closed meanwhile has
 * nothing new.
 * @param mailboxHref The mailbox; `null` for a character without an open inbox.
 * @param checkSession Reads the session again. An inbox signal without a mailbox may mean that the inbox was just
 * opened, and only the session has its link.
 */
export function useNewMessages(
  client: ApiClient,
  mailboxHref: string | null,
  checkSession: () => Promise<void>,
): NewArrivals {
  const [attempt, setAttempt] = useState(0);
  const [top, setTop] = useState<InboxTop | null>(null);
  const [baseline, reset] = useBaseline('arrivals.messages', top);
  const latestBaseline = useRef(baseline);
  latestBaseline.current = baseline;
  const readAgain = () => setAttempt((count) => count + 1);
  useLiveSignal('inbox', mailboxHref === null ? () => void checkSession() : readAgain);

  useEffect(() => {
    if (mailboxHref === null) {
      return undefined;
    }
    let active = true;
    let retry: ReturnType<typeof setTimeout> | undefined;
    const read = async () => {
      const mailbox = await loadMailbox(client, mailboxHref);
      const loaded = await readInboxTop(
        (pageNumber) => loadMessagePage(client, mailbox, 'inbox', pageNumber),
        latestBaseline.current,
      );
      if (active) {
        setTop(loaded);
      }
    };
    read().catch((error: unknown) => {
      if (!active) {
        return;
      }
      if (errorCodeOf(error) === noInboxCode) {
        setTop((last) => (last === null ? null : allRead(last)));
      } else {
        retry = setTimeout(() => setAttempt((count) => count + 1), retryAfterFailureMs);
      }
    });
    return () => {
      active = false;
      clearTimeout(retry);
    };
  }, [attempt, client, mailboxHref]);

  return {
    count:
      mailboxHref === null || baseline === null || top === null
        ? 0
        : countNewMessages(baseline, top),
    reset,
  };
}
