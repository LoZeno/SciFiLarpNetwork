import type { ReactNode } from 'react';
import { AboutLink } from '../about/AboutLink';
import { LanguageSelector } from '../app/LanguageSelector';
import { ScreenPanels } from '../hud/ScreenStage';
import { NetworkBackground } from '../themes/NetworkBackground';
import type { DeviceNetwork } from './deviceNetworks';

/**
 * A screen before sign-in in a network's look: its background and theme, a base-filled bar with its name, then the
 * content. Every state of such a screen, loading and failures included, renders inside it once the network is known. The
 * pages of a signed-in character have `SignedInScreen` instead.
 */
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
      <div className="network-screen">
        <header className="network-bar hud-main-frame hud-cut hud-frame">
          <h1>{network.name}</h1>
          <div className="bar-actions">
            <LanguageSelector />
            <AboutLink />
          </div>
        </header>
        <div className="hud-ticks" aria-hidden="true" />
        <ScreenPanels>{children}</ScreenPanels>
      </div>
    </NetworkBackground>
  );
}
