import { createContext, useContext, type RefObject } from 'react';
import type { DeviceNetwork } from './deviceNetworks';

/** The networks last read on this device, so that a screen has its network's look while it reads them again. */
export const LastNetworksContext = createContext<RefObject<readonly DeviceNetwork[]> | null>(null);

export function useLastNetwork(code: string | undefined): DeviceNetwork | undefined {
  return useContext(LastNetworksContext)?.current.find((network) => network.code === code);
}
