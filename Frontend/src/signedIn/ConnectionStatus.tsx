import { useEffect } from 'react';
import { useIsConnected } from '../api/connection';
import { askServerForAnswer } from '../device/deviceApi';
import { useLocale } from '../i18n/LocaleProvider';

const checkWhileConnectedMs = 30_000;
const checkWhileLostMs = 10_000;

function useConnectionChecks(isConnected: boolean): void {
  useEffect(() => {
    const check = () => {
      if (document.visibilityState === 'visible') {
        void askServerForAnswer();
      }
    };
    const timer = window.setInterval(check, isConnected ? checkWhileConnectedMs : checkWhileLostMs);
    window.addEventListener('online', check);
    document.addEventListener('visibilitychange', check);
    return () => {
      window.clearInterval(timer);
      window.removeEventListener('online', check);
      document.removeEventListener('visibilitychange', check);
    };
  }, [isConnected]);
}

/** Whether the server answers, as an icon and words, so colour is never the only sign (SPEC-58). */
export function ConnectionStatus() {
  const { t } = useLocale();
  const isConnected = useIsConnected();
  useConnectionChecks(isConnected);
  return (
    <span className="connection-status" aria-live="polite">
      <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
        <circle cx="12" cy="12" r="8" />
        {isConnected ? (
          <circle cx="12" cy="12" r="3" fill="currentColor" />
        ) : (
          <path d="M5 19 19 5" />
        )}
      </svg>
      {t(isConnected ? 'connection.connected' : 'connection.lost')}
    </span>
  );
}
