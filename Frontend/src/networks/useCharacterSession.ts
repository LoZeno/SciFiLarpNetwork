import { useEffect, useRef, useState } from 'react';
import { ApiError, type ApiClient } from '../api/client';
import {
  characterSessionRelation,
  deviceRelation,
  type SirenAction,
  type SirenEntity,
} from '../api/siren';
import { linkHref } from '../device/deviceApi';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import {
  characterSessionEndedCode,
  endCharacterSessionActionName,
  findAction,
  readSignedInCharacter,
  type SignedInCharacter,
} from './characterSession';
import { networkNotAllowedCode, type DeviceNetwork } from './deviceNetworks';
import { errorCodeOf } from './useDeviceNetworks';

export type SessionLoad =
  | { readonly state: 'loading' }
  | {
      readonly state: 'loaded';
      readonly character: SignedInCharacter;
      readonly endSession: SirenAction | null;
    }
  /** The device's character is signed in to another network; a device has one session at a time. */
  | { readonly state: 'elsewhere'; readonly networkCode: string }
  | { readonly state: 'failed'; readonly code: string };

/** Opens the session's network. A session cannot be used on a network closed to this device, so it counts as ended. */
async function openSessionNetwork(client: ApiClient, network: DeviceNetwork): Promise<SirenEntity> {
  try {
    return await client.getResource(network.href);
  } catch (error: unknown) {
    throw error instanceof ApiError && error.code === networkNotAllowedCode
      ? new ApiError(error.status, characterSessionEndedCode)
      : error;
  }
}

/** Reads this device's character session from the server; the browser keeps no copy of it. */
async function loadSession(client: ApiClient, network: DeviceNetwork): Promise<SessionLoad> {
  const sessionHref = linkHref(await openSessionNetwork(client, network), characterSessionRelation);
  if (sessionHref === null) {
    throw new ApiError(500, 'errors.requestFailed');
  }

  const session = await client.getResource(sessionHref);
  const character = readSignedInCharacter(session);
  if (character === null) {
    throw new ApiError(500, 'errors.requestFailed');
  }

  if (character.networkCode !== network.code) {
    return { state: 'elsewhere', networkCode: character.networkCode };
  }

  return {
    state: 'loaded',
    character,
    endSession: findAction(session, endCharacterSessionActionName),
  };
}

/** The network this device's character is signed in to, or `null` when the server names none. */
export async function loadSessionNetworkCode(client: ApiClient): Promise<string | null> {
  const deviceHref = linkHref(await client.discover(), deviceRelation);
  if (deviceHref === null) {
    return null;
  }

  const sessionHref = linkHref(await client.getResource(deviceHref), characterSessionRelation);
  if (sessionHref === null) {
    return null;
  }

  return readSignedInCharacter(await client.getResource(sessionHref))?.networkCode ?? null;
}

function isRefusal(error: unknown): boolean {
  return error instanceof ApiError && (error.status === 401 || error.status === 403);
}

/**
 * The character session of this device on `network`, read again whenever `attempt` changes.
 *
 * It is also checked again whenever `page` changes, so the player is offered what the server allows now (SPEC-58), and
 * when the player comes back to the page, because the session may have ended meanwhile, for example in another tab
 * (WEBFORM-26). A page the browser restores from memory shows nothing until the answer; the other checks keep the
 * content, and keep it too when the server cannot be reached, so typed text is not lost.
 */
export function useCharacterSession(
  network: DeviceNetwork | undefined,
  attempt: number,
  page: string,
): SessionLoad {
  const client = useDeviceApiClient();
  const [load, setLoad] = useState<SessionLoad>({ state: 'loading' });
  const checkNow = useRef<(() => void) | null>(null);
  const checkedPage = useRef(page);

  useEffect(() => {
    if (network === undefined) {
      return undefined;
    }

    let latestRead = 0;

    const read = async () => {
      const thisRead = ++latestRead;
      const settle = (next: (shown: SessionLoad) => SessionLoad) => {
        if (thisRead === latestRead) {
          setLoad(next);
        }
      };

      try {
        const loaded = await loadSession(client, network);
        settle(() => loaded);
      } catch (error: unknown) {
        settle((shown) =>
          shown.state === 'loaded' && !isRefusal(error)
            ? shown
            : { state: 'failed', code: errorCodeOf(error) },
        );
      }
    };

    const readFromStart = () => {
      setLoad({ state: 'loading' });
      void read();
    };

    const readWhenRestored = (event: PageTransitionEvent) => {
      if (event.persisted) {
        readFromStart();
      }
    };
    const checkWhenVisible = () => {
      if (document.visibilityState === 'visible') {
        void read();
      }
    };

    readFromStart();
    checkNow.current = () => void read();
    window.addEventListener('pageshow', readWhenRestored);
    document.addEventListener('visibilitychange', checkWhenVisible);

    return () => {
      latestRead += 1;
      checkNow.current = null;
      window.removeEventListener('pageshow', readWhenRestored);
      document.removeEventListener('visibilitychange', checkWhenVisible);
    };
  }, [attempt, client, network]);

  useEffect(() => {
    if (checkedPage.current !== page) {
      checkedPage.current = page;
      checkNow.current?.();
    }
  }, [page]);

  return load;
}
