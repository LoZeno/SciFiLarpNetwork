import type { ReactNode } from 'react';
import { LanguageSelector } from '../app/LanguageSelector';
import { NetworkBackground } from '../themes/NetworkBackground';
import type { DeviceNetwork } from './deviceNetworks';

/**
 * A screen in a network's look: its background and theme, a base-filled bar with its name, then the content. Every
 * state of a known network's page, loading and failures included, renders inside it.
 *
 * @param offersLanguageChoice Set only on screens before sign-in; the language is fixed afterwards (SPEC-43).
 */
export function NetworkScreen({
  network,
  offersLanguageChoice = false,
  children,
}: {
  readonly network: DeviceNetwork;
  readonly offersLanguageChoice?: boolean;
  readonly children: ReactNode;
}) {
  return (
    <NetworkBackground
      theme={network.theme}
      {...(network.backgroundImageUrl === undefined
        ? {}
        : { imageUrl: network.backgroundImageUrl })}
    >
      <div className="network-screen">
        <header className="network-bar hud-main-frame hud-cut hud-frame">
          <h1>{network.name}</h1>
          {offersLanguageChoice && <LanguageSelector />}
        </header>
        <div className="hud-ticks" aria-hidden="true" />
        {children}
      </div>
    </NetworkBackground>
  );
}
