import type { ReactNode } from 'react';
import { AboutLink } from '../about/AboutLink';
import { LanguageSelector } from '../app/LanguageSelector';
import { HudButton } from '../hud/HudButton';
import { useLocale } from '../i18n/LocaleProvider';
import { NetworkBackground } from '../themes/NetworkBackground';
import type { DeviceNetwork } from './deviceNetworks';

/**
 * A screen in a network's look: its background and theme, a base-filled bar with its name, then the content. Every
 * state of a known network's page, loading and failures included, renders inside it.
 *
 * @param offersLanguageChoice Set only on screens before sign-in; the language is fixed afterwards (SPEC-43).
 * @param onSignOut Set only while a character is signed in; shows **Sign out** in the bar (WEBFORM-26).
 */
export function NetworkScreen({
  network,
  offersLanguageChoice = false,
  onSignOut,
  children,
}: {
  readonly network: DeviceNetwork;
  readonly offersLanguageChoice?: boolean;
  readonly onSignOut?: (() => void) | undefined;
  readonly children: ReactNode;
}) {
  const { t } = useLocale();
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
            {offersLanguageChoice && <LanguageSelector />}
            <AboutLink />
            {onSignOut !== undefined && (
              <HudButton onClick={onSignOut}>{t('networkSignIn.signOut')}</HudButton>
            )}
          </div>
        </header>
        <div className="hud-ticks" aria-hidden="true" />
        {children}
      </div>
    </NetworkBackground>
  );
}
