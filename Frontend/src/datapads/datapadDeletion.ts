import { ApiError, type ApiClient } from '../api/client';
import { ClientRequests, type RecordCommand } from '../api/clientRequests';
import type { SirenAction } from '../api/siren';
import { useSessionState } from '../signedIn/sessionMemory';

/** A folder or file of a read-write datapad that the player can delete (SPEC-66). */
export interface DeletableItem {
  readonly itemId: string;
  readonly name: string;
  /** The version the player saw; the server refuses to delete a newer one. */
  readonly version: number;
  readonly remove: SirenAction;
}

/**
 * Client request ids of deletes, in the session's memory like the open datapad, so a delete whose answer was lost is
 * still the same delete after the player visits another page.
 * @param close The close action of the datapad last read; `null` while none was read.
 */
export function useDeletionRequests(client: ApiClient, close: SirenAction | null): ClientRequests {
  const [deletions] = useSessionState('datapads.deletionRequests', () => {
    const server: { close: SirenAction | null } = { close };
    const requests = new ClientRequests(
      (action, values) => client.submitAction(action, values, { mayGiveUp: true }),
      async (_kind, requestId) => {
        const entity =
          server.close === null
            ? null
            : await client.submitAction(server.close, { requestId }, { mayGiveUp: true });
        if (typeof entity?.properties?.succeeded !== 'boolean') {
          throw new ApiError(500, 'errors.requestFailed');
        }
        return entity.properties.succeeded ? entity : null;
      },
    );
    return { server, requests };
  });
  deletions.server.close = close ?? deletions.server.close;
  return deletions.requests;
}

/**
 * Deletes the item. It is sent even when an earlier delete of the same item turns out to have worked: a newer version in
 * the tree means that an administrator restored it since.
 */
export async function deleteItem(
  requests: ClientRequests,
  { itemId, version, remove }: DeletableItem,
): Promise<void> {
  const command: RecordCommand = {
    kind: 'delete',
    subject: itemId,
    action: remove,
    values: { version },
  };
  await requests.settle(command);
  await requests.send(command);
}
