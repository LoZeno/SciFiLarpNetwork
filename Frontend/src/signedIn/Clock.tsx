import { useEffect, useState } from 'react';
import { useLocale } from '../i18n/LocaleProvider';

const minuteMs = 60_000;

/** The device's time in hours and minutes. */
export function Clock() {
  const { locale } = useLocale();
  const [now, setNow] = useState(() => new Date());

  useEffect(() => {
    const timer = window.setTimeout(() => setNow(new Date()), minuteMs - (Date.now() % minuteMs));
    return () => window.clearTimeout(timer);
  }, [now]);

  return (
    <time className="bar-clock">
      {now.toLocaleTimeString(locale, { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' })}
    </time>
  );
}
