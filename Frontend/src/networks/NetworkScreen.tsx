import type { ReactNode } from 'react';
import { LanguageSelector } from '../app/LanguageSelector';
import { NetworkBackground } from '../themes/NetworkBackground';
import type { DeviceNetwork } from './deviceNetworks';

/** A screen in a network's look: its background, a bar with its name and the language choice, then the content. */
export function NetworkScreen({
  network,
  children,
}: {
  readonly network: DeviceNetwork;
  readonly children: ReactNode;
}) {
  return (
    <NetworkBackground
      theme={network.theme}
      {...(network.backgroundImageUrl === undefined
        ? {}
        : { imageUrl: network.backgroundImageUrl })}
    >
      <div className="network-sign-in">
        <header className="network-sign-in-bar">
          <h1 className="network-sign-in-name">{network.name}</h1>
          <LanguageSelector />
        </header>
        {children}
      </div>
    </NetworkBackground>
  );
}
