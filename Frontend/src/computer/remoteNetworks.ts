import type { ApiClient } from '../api/client';
import type { SirenEntity } from '../api/siren';
import { useSessionState } from '../signedIn/sessionMemory';

/** A network that the signed-in one bridges to (SPEC-50). */
export interface RemoteNetwork {
  readonly networkId: string;
  readonly name: string;
  /** Its level, only while the game shows levels to hackers (SPEC-26). */
  readonly protectionLevel: number | null;
}

export interface RemoteNetworks {
  /** By name, as the server orders them. */
  readonly networks: readonly RemoteNetwork[];
  /** The network the hacker is in, which may have no bridge any more. */
  readonly open: Pick<RemoteNetwork, 'networkId' | 'name'> | null;
}

export async function loadRemoteNetworks(client: ApiClient, href: string): Promise<RemoteNetworks> {
  const entity = await client.getResource(href);
  const { openNetworkId, openNetworkName } = entity.properties ?? {};
  return {
    networks: (entity.entities ?? []).map(readNetwork).filter((network) => network !== null),
    open:
      typeof openNetworkId === 'string' && typeof openNetworkName === 'string'
        ? { networkId: openNetworkId, name: openNetworkName }
        : null,
  };
}

function readNetwork({ properties }: SirenEntity): RemoteNetwork | null {
  const { networkId, name, protectionLevel } = properties ?? {};
  return typeof networkId === 'string' && typeof name === 'string'
    ? {
        networkId,
        name,
        protectionLevel: typeof protectionLevel === 'number' ? protectionLevel : null,
      }
    : null;
}

/** Whether the Computer screen says that the connection was closed. The page of the breach sets this before it leaves. */
export function useRemoteBreachEnded() {
  return useSessionState('computer.remoteBreachEnded', () => false);
}
