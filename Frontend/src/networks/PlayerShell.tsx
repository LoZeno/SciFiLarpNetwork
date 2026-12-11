import type { ReactNode } from 'react';
import { LanguageSelector } from '../app/LanguageSelector';
import { useLocale } from '../i18n/LocaleProvider';
import { isMessageKey } from '../i18n/messages';

/** The frame of the player screens before sign-in: product name, language choice, content. */
export function PlayerShell({ children }: { readonly children: ReactNode }) {
  const { t } = useLocale();
  return (
    <div className="application-shell player-shell">
      <header className="top-bar">
        <span className="brand">
          <span className="brand-mark" aria-hidden="true">
            S
          </span>
          <span>{t('app.name')}</span>
        </span>
        <LanguageSelector />
      </header>
      <main className="main-content player-content">{children}</main>
    </div>
  );
}

export function LoadingPanel() {
  const { t } = useLocale();
  return (
    <div className="loading-panel" role="status" aria-live="polite">
      <span className="loading-indicator" aria-hidden="true" />
      <span>{t('common.loading')}</span>
    </div>
  );
}

export function LoadFailure({
  code,
  onRetry,
}: {
  readonly code: string;
  readonly onRetry: () => void;
}) {
  const { t } = useLocale();
  return (
    <section className="error-panel" role="alert">
      <p>{t(isMessageKey(code) ? code : 'errors.requestFailed')}</p>
      <button className="button button-primary" type="button" onClick={onRetry}>
        {t('common.retry')}
      </button>
    </section>
  );
}
