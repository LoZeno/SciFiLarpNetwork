import { useEffect, useRef, useState, type ReactNode } from 'react';
import { useNavigate } from 'react-router-dom';
import { useLocale } from '../i18n/LocaleProvider';
import { createDeviceApiClient, deviceRegistrationPath, isDeviceRegistered } from './deviceApi';

/** Sends a browser that is not a registered device to the registration screen before showing a player page. */
export function DeviceGate({ children }: { readonly children: ReactNode }) {
  const { locale, t } = useLocale();
  const localeRef = useRef(locale);
  localeRef.current = locale;
  const navigate = useNavigate();
  const [checked, setChecked] = useState(false);

  useEffect(() => {
    let active = true;
    void isDeviceRegistered(createDeviceApiClient(() => localeRef.current)).then((registered) => {
      if (!active) {
        return;
      }

      if (registered) {
        setChecked(true);
      } else {
        navigate(deviceRegistrationPath, { replace: true });
      }
    });

    return () => {
      active = false;
    };
  }, [navigate]);

  if (!checked) {
    return (
      <div className="loading-panel" role="status" aria-live="polite">
        <span className="loading-indicator" aria-hidden="true" />
        <span>{t('common.loading')}</span>
      </div>
    );
  }

  return children;
}
