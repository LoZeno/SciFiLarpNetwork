import { useEffect, useRef, useState, type ReactNode } from 'react';
import { AboutLink } from '../about/AboutLink';
import { HudButton } from '../hud/HudButton';
import { useLocale } from '../i18n/LocaleProvider';
import { NavigationPane, type NavigationArea } from '../navigation/NavigationPane';
import type { DeviceNetwork } from '../networks/deviceNetworks';
import { NetworkBackground } from '../themes/NetworkBackground';
import { Clock } from './Clock';
import { ConnectionStatus } from './ConnectionStatus';
import { LayersProvider, useLayerStack } from './layers';
import { UnsavedTextGuard, useLeave } from './unsavedText';

/** What the frame offers only once the character's session has been read. */
export interface SignedInControls {
  readonly areas: readonly NavigationArea[];
  readonly onSignOut: (() => void) | undefined;
}

function classNames(...names: readonly (string | false)[]): string {
  return names.filter((name) => name !== false).join(' ');
}

/**
 * The frame every page of a signed-in character shares, in the network's look (SPEC-58): the top bar and the
 * Navigation pane stay while the pages in the middle change. Panels in front and the open pane dim what is behind.
 *
 * @param offersAbout Cleared only on the About page itself (WEBFORM-37).
 * @param notice Shown in the bar on a wide screen, and floating under it where the bar has no room (SPEC-61).
 */
export function SignedInScreen({
  network,
  controls,
  offersAbout,
  notice,
  children,
}: {
  readonly network: DeviceNetwork;
  readonly controls?: SignedInControls | undefined;
  readonly offersAbout: boolean;
  readonly notice?: ReactNode;
  readonly children: ReactNode;
}) {
  const [isPaneChosenOpen, setPaneOpen] = useState(false);
  const isPaneOpen = isPaneChosenOpen && controls !== undefined;
  const region = useRef<HTMLElement>(null);
  const { layers, setContainer, dismissFront } = useLayerStack(isPaneOpen, () => region.current);
  const hasLayers = layers.ids.length > 0;
  useEscape(isPaneOpen ? () => setPaneOpen(false) : dismissFront);

  return (
    <NetworkBackground
      theme={network.theme}
      {...(network.backgroundImageUrl === undefined
        ? {}
        : { imageUrl: network.backgroundImageUrl })}
    >
      <LayersProvider layers={layers}>
        <UnsavedTextGuard>
          <div className="signed-in-screen">
            <header
              className={classNames('network-bar hud-main-frame hud-frame', isPaneOpen && 'dimmed')}
            >
              <div className="bar-backing hud-main-frame hud-cut" aria-hidden="true" />
              <h1>{network.name}</h1>
              <div className="bar-actions">
                <Clock />
                <ConnectionStatus />
                {offersAbout && <AboutLink />}
                {controls?.onSignOut !== undefined && <SignOut onSignOut={controls.onSignOut} />}
              </div>
              {notice}
            </header>
            <div className="hud-ticks" aria-hidden="true" />
            <main
              ref={region}
              className="page-region"
              inert={hasLayers}
              aria-hidden={hasLayers || undefined}
            >
              {children}
            </main>
            <div
              className={classNames(
                'dim-sheet',
                (isPaneOpen || hasLayers) && 'dim-sheet-on',
                hasLayers && 'dim-sheet-closes',
              )}
              aria-hidden="true"
              onClick={() => layers.dismissByClick(() => dismissFront?.())}
            />
            <div ref={setContainer} className="front-layers" />
            {controls !== undefined && (
              <NavigationPane areas={controls.areas} isOpen={isPaneOpen} setOpen={setPaneOpen} />
            )}
          </div>
        </UnsavedTextGuard>
      </LayersProvider>
    </NetworkBackground>
  );
}

function SignOut({ onSignOut }: { readonly onSignOut: () => void }) {
  const { t } = useLocale();
  const leave = useLeave();
  return <HudButton onClick={() => leave(onSignOut)}>{t('networkSignIn.signOut')}</HudButton>;
}

/** Escape closes only the frontmost thing. */
function useEscape(close: (() => void) | undefined): void {
  const closeRef = useRef(close);
  closeRef.current = close;
  useEffect(() => {
    const closeOnEscape = (event: KeyboardEvent) => {
      if (event.key === 'Escape' && !event.defaultPrevented) {
        closeRef.current?.();
      }
    };
    document.addEventListener('keydown', closeOnEscape);
    return () => document.removeEventListener('keydown', closeOnEscape);
  }, []);
}
