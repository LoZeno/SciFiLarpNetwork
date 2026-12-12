import { useMemo, useRef } from 'react';
import type { ApiClient } from '../api/client';
import { useLocale } from '../i18n/LocaleProvider';
import { createDeviceApiClient } from './deviceApi';

/** One API client for the player screens, which always asks in the language currently chosen. */
export function useDeviceApiClient(): ApiClient {
  const { locale } = useLocale();
  const localeRef = useRef(locale);
  localeRef.current = locale;
  return useMemo(() => createDeviceApiClient(() => localeRef.current), []);
}
