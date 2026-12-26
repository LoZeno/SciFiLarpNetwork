import { useMemo, useRef, type RefObject } from 'react';
import { ApiError, type ApiClient } from '../api/client';
import { ClientRequests } from '../api/clientRequests';
import type { SirenAction, SirenEntity } from '../api/siren';
import { closeContactRequest } from '../contacts/contacts';
import { useSessionState, type SetSessionState } from '../signedIn/sessionMemory';

/** Closes an unanswered request through a close action; every area answers the same way. */
type CloseRequest = (
  client: ApiClient,
  action: SirenAction,
  kind: string,
  requestId: string,
) => Promise<SirenEntity | null>;

/**
 * Client request ids for one area's commands, closed through the close action that `close` holds when a lost answer
 * has to be settled. The action comes from the last read of that area, which may be read again meanwhile.
 */
export function newClientRequests(
  client: ApiClient,
  close: { readonly current: SirenAction | null },
  closeRequest: CloseRequest = closeContactRequest,
): ClientRequests {
  return new ClientRequests(
    (action, values) => client.submitAction(action, values, { mayGiveUp: true }),
    (kind, requestId) => {
      if (close.current === null) {
        throw new ApiError(500, 'errors.requestFailed');
      }
      return closeRequest(client, close.current, kind, requestId);
    },
  );
}

/** The draft whose send waits for its answer, in the session's memory, so a panel shown again still waits for it. */
export function useSendingDraftId(): [string | null, SetSessionState<string | null>] {
  return useSessionState<string | null>('mailbox.sending', () => null);
}

/** Client request ids that last while the page is open; set `close` once the area's close action is known. */
export function usePageRequests(
  client: ApiClient,
  closeRequest?: CloseRequest,
): { readonly requests: ClientRequests; readonly close: RefObject<SirenAction | null> } {
  const close = useRef<SirenAction | null>(null);
  const requests = useMemo(
    () => newClientRequests(client, close, closeRequest),
    [client, closeRequest],
  );
  return { requests, close };
}
