import type { ReactNode } from 'react';
import { AboutLink } from '../about/AboutLink';
import { LanguageSelector } from '../app/LanguageSelector';
import { HudButton } from '../hud/HudButton';
import { ScreenPanels } from '../hud/ScreenStage';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { isMessageKey } from '../i18n/messages';

/**
 * The frame of the player screens before a network is known, in Blue: product name, then content.
 *
 * @param offersLanguageChoice Set only on screens before sign-in; the language is fixed afterwards (SPEC-43).
 * @param offersAbout Cleared only on the About page itself (WEBFORM-37).
 */
export function PlayerShell({
  className,
  offersLanguageChoice = false,
  offersAbout = true,
  children,
}: {
  readonly className?: string;
  readonly offersLanguageChoice?: boolean;
  readonly offersAbout?: boolean;
  readonly children: ReactNode;
}) {
  const { t } = useLocale();
  return (
    <div
      className={`application-shell player-shell${className === undefined ? '' : ` ${className}`}`}
    >
      <header className="top-bar hud-frame">
        <span className="brand">
          <span className="brand-mark hud-cut" aria-hidden="true">
            S
          </span>
          <span>{t('app.name')}</span>
        </span>
        <div className="bar-actions">
          {offersLanguageChoice && <LanguageSelector />}
          {offersAbout && <AboutLink />}
        </div>
      </header>
      <div className="hud-ticks" aria-hidden="true" />
      <main className="main-content player-content">
        <ScreenPanels>{children}</ScreenPanels>
      </main>
    </div>
  );
}

export function LoadingPanel() {
  const { t } = useLocale();
  return (
    <div className="loading-panel hud-cut hud-frame" role="status" aria-live="polite">
      <span className="loading-indicator" aria-hidden="true" />
      <span>{t('common.loading')}</span>
    </div>
  );
}

/** A failed load with a Retry button; `children` follow it inside the same message, such as a way elsewhere. */
export function LoadFailure({
  code,
  onRetry,
  children,
}: {
  readonly code: string;
  readonly onRetry: () => void;
  readonly children?: ReactNode;
}) {
  const { t } = useLocale();
  return (
    <StatusMessage kind="error">
      <p>{t(isMessageKey(code) ? code : 'errors.requestFailed')}</p>
      <HudButton variant="main" onClick={onRetry}>
        {t('common.retry')}
      </HudButton>
      {children}
    </StatusMessage>
  );
}
