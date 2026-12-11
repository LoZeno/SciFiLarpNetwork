import { useEffect, useMemo, useRef, useState } from 'react';
import { ApiError } from '../api/client';
import { createDeviceApiClient } from '../device/deviceApi';
import { useLocale } from '../i18n/LocaleProvider';
import { loadDeviceNetworks, type DeviceNetwork } from './deviceNetworks';

export type DeviceNetworksLoad =
  | { readonly state: 'loading' }
  | { readonly state: 'loaded'; readonly networks: readonly DeviceNetwork[] }
  | { readonly state: 'failed'; readonly code: string };

export function errorCodeOf(error: unknown): string {
  return error instanceof ApiError ? error.code : 'errors.requestFailed';
}

/** Loads this device's networks, and loads them again whenever `attempt` changes. */
export function useDeviceNetworks(attempt: number): DeviceNetworksLoad {
  const { locale } = useLocale();
  const localeRef = useRef(locale);
  localeRef.current = locale;
  const client = useMemo(() => createDeviceApiClient(() => localeRef.current), []);
  const [load, setLoad] = useState<DeviceNetworksLoad>({ state: 'loading' });

  useEffect(() => {
    let active = true;
    setLoad({ state: 'loading' });
    void loadDeviceNetworks(client)
      .then((networks) => {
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
  }, [attempt, client]);

  return load;
}
