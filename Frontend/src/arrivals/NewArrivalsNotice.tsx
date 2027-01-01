import { alertText, type BreachAlert } from '../breachAlerts/breachAlerts';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { formatNumber, useLocale } from '../i18n/LocaleProvider';
import { translate, translatePlural, type Locale, type PluralMessageKey } from '../i18n/messages';
import { TopBarNotice } from '../signedIn/TopBarNotice';
import { useNewAlerts } from './useNewAlerts';
import { useNewMessages } from './useNewMessages';
import { useNewStories } from './useNewStories';

function countText(key: PluralMessageKey, count: number, locale: Locale): string {
  return translatePlural(locale, key, count).replace('{0}', formatNumber(count, locale));
}

/** One alert says what happened; more of them are counted. */
function alertsText(alerts: readonly BreachAlert[], locale: Locale): readonly string[] {
  const [first] = alerts;
  if (first === undefined) {
    return [];
  }
  return [
    alerts.length === 1
      ? alertText(first, (key) => translate(locale, key))
      : countText('arrivals.alerts', alerts.length, locale),
  ];
}

/** Such as “2 new unread news; 1 new unread message”, without a kind that has none; `null` when no kind has any. */
function newArrivalsText(
  alerts: readonly BreachAlert[],
  news: number,
  messages: number,
  locale: Locale,
): string | null {
  const parts = [
    ...alertsText(alerts, locale),
    ...(news > 0 ? [countText('arrivals.news', news, locale)] : []),
    ...(messages > 0 ? [countText('arrivals.messages', messages, locale)] : []),
  ];
  return parts.length === 0 ? null : parts.join('; ');
}

/**
 * Tells the player, on every page, how many news stories and messages came in since the page frame opened or the
 * notice was last closed, and are still unread (SPEC-61). What was there before is in the session's memory, so a page change
 * keeps the counts, and a reload or the end of the session drops them. Before them come the breach alerts the character has not seen, which
 * the server remembers (SPEC-70).
 */
export function NewArrivalsNotice({
  alertsHref,
  newsHref,
  mailboxHref,
  checkSession,
}: {
  readonly alertsHref: string | null;
  readonly newsHref: string | null;
  readonly mailboxHref: string | null;
  readonly checkSession: () => Promise<void>;
}) {
  const { locale } = useLocale();
  const client = useDeviceApiClient();
  const breaches = useNewAlerts(client, alertsHref);
  const news = useNewStories(client, newsHref);
  const messages = useNewMessages(client, mailboxHref, checkSession);
  return (
    <TopBarNotice
      text={newArrivalsText(breaches.alerts, news.count, messages.count, locale)}
      onClose={() => {
        breaches.close();
        news.reset();
        messages.reset();
      }}
    />
  );
}
