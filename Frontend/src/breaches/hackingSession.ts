import type { ApiClient } from '../api/client';
import {
  breachRelation,
  hackingChallengesRelation,
  hackingSessionRelation,
  type SirenAction,
  type SirenEntity,
} from '../api/siren';
import { linkHref } from '../device/deviceApi';
import { unreadable } from '../identification/cardIdentification';
import { characterSessionEndedCode, findAction } from '../networks/characterSession';
import { readNetworkLook, type NetworkLook } from '../networks/deviceNetworks';
import { errorCodeOf } from '../networks/useDeviceNetworks';

export const hackingAccessActionName = 'hacking-access';

const breachEndedCode = 'errors.breachEnded';

/** A hacker let in to the hacking access of a network on this device; it is no character session (SPEC-68). */
export interface HackingSession {
  /** Tells this session from the next one on the same device. */
  readonly sessionId: string;
  readonly networkId: string;
  readonly networkCode: string;
  /** Where the session is read again, which also tells the server that the page is still there. */
  readonly href: string;
  readonly challengesHref: string;
  /** The breached network; `null` until it opens. */
  readonly breachHref: string | null;
  /** The network's level, only while the game shows levels to hackers (SPEC-26). */
  readonly protectionLevel: number | null;
  /**
   * The breached network, when a signed-in character came in through a bridge (SPEC-50); `null` at the hacking access.
   */
  readonly remoteNetwork: NetworkLook | null;
  readonly leave: SirenAction;
}

/** Whether a refusal says that there is no hacking session any more, so nothing of it may stay on screen. */
export function isClosedConnection(code: string): boolean {
  return code === breachEndedCode || code === characterSessionEndedCode;
}

export function readHackingSession(entity: SirenEntity | null): HackingSession {
  const { sessionId, networkId, networkCode, isRemote, protectionLevel } = entity?.properties ?? {};
  const href = entity === null ? null : linkHref(entity, 'self');
  const challengesHref = entity === null ? null : linkHref(entity, hackingChallengesRelation);
  const leave = entity === null ? null : findAction(entity, 'leave');
  const remoteNetwork = isRemote === true ? (entity?.entities ?? []).map(readNetworkLook)[0] : null;
  if (
    entity === null ||
    remoteNetwork === undefined ||
    (isRemote === true && remoteNetwork === null) ||
    typeof sessionId !== 'string' ||
    typeof networkId !== 'string' ||
    typeof networkCode !== 'string' ||
    href === null ||
    challengesHref === null ||
    leave === null
  ) {
    throw unreadable();
  }
  return {
    sessionId,
    networkId,
    networkCode,
    href,
    challengesHref,
    breachHref: linkHref(entity, breachRelation),
    protectionLevel: typeof protectionLevel === 'number' ? protectionLevel : null,
    remoteNetwork,
    leave,
  };
}

/**
 * Reads the hacking session of this device, which counts as contact from the page.
 * @throws ApiError whose code `isClosedConnection` when there is none, or no longer.
 */
export async function loadHackingSession(client: ApiClient, href: string): Promise<HackingSession> {
  return readHackingSession(await client.getResource(href));
}

/** The session a reloaded page goes on with; one of another network, or through a bridge, does not count. */
export async function findHackingSession(
  client: ApiClient,
  network: SirenEntity,
  networkId: string,
): Promise<HackingSession | null> {
  const href = linkHref(network, hackingSessionRelation);
  if (href === null) {
    return null;
  }
  try {
    const session = await loadHackingSession(client, href);
    return session.networkId === networkId && session.remoteNetwork === null ? session : null;
  } catch (error: unknown) {
    if (isClosedConnection(errorCodeOf(error))) {
      return null;
    }
    throw error;
  }
}
