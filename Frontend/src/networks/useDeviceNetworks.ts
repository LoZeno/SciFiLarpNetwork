import { useContext, useEffect, useState } from 'react';
import { ApiError } from '../api/client';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { loadDeviceNetworks, type DeviceNetwork } from './deviceNetworks';
import { LastNetworksContext } from './lastNetworks';

export type DeviceNetworksLoad =
  | { readonly state: 'loading' }
  | { readonly state: 'loaded'; readonly networks: readonly DeviceNetwork[] }
  | { readonly state: 'failed'; readonly code: string };

export function errorCodeOf(error: unknown): string {
  return error instanceof ApiError ? error.code : 'errors.requestFailed';
}

/** Loads this device's networks, and loads them again whenever `attempt` changes. */
export function useDeviceNetworks(attempt: number): DeviceNetworksLoad {
  const client = useDeviceApiClient();
  const lastNetworks = useContext(LastNetworksContext);
  const [load, setLoad] = useState<DeviceNetworksLoad>({ state: 'loading' });

  useEffect(() => {
    let active = true;
    setLoad({ state: 'loading' });
    void loadDeviceNetworks(client)
      .then((networks) => {
        if (lastNetworks !== null) {
          lastNetworks.current = networks;
        }
        if (active) {
          setLoad({ state: 'loaded', networks });
        }
      })
      .catch((error: unknown) => {
        if (active) {
          setLoad({ state: 'failed', code: errorCodeOf(error) });
        }
      });

    return () => {
      active = false;
    };
  }, [attempt, client, lastNetworks]);

  return load;
}
