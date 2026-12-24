import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { formatNumber, useLocale } from '../i18n/LocaleProvider';
import { translatePlural, type Locale, type PluralMessageKey } from '../i18n/messages';
import { TopBarNotice } from '../signedIn/TopBarNotice';
import { useNewMessages } from './useNewMessages';
import { useNewStories } from './useNewStories';

function countText(key: PluralMessageKey, count: number, locale: Locale): string {
  return translatePlural(locale, key, count).replace('{0}', formatNumber(count, locale));
}

/** Such as “2 new unread news; 1 new unread message”, without a kind that has none; `null` when neither has any. */
function newArrivalsText(news: number, messages: number, locale: Locale): string | null {
  const parts = [
    ...(news > 0 ? [countText('arrivals.news', news, locale)] : []),
    ...(messages > 0 ? [countText('arrivals.messages', messages, locale)] : []),
  ];
  return parts.length === 0 ? null : parts.join('; ');
}

/**
 * Tells the player, on every page, how many news stories and messages came in since the page frame opened or the
 * notice was last closed, and are still unread (SPEC-61). The counts live here, so a page change keeps them, and a
 * reload or the end of the session drops them.
 */
export function NewArrivalsNotice({
  newsHref,
  mailboxHref,
  checkSession,
}: {
  readonly newsHref: string | null;
  readonly mailboxHref: string | null;
  readonly checkSession: () => Promise<void>;
}) {
  const { locale } = useLocale();
  const client = useDeviceApiClient();
  const news = useNewStories(client, newsHref);
  const messages = useNewMessages(client, mailboxHref, checkSession);
  return (
    <TopBarNotice
      text={newArrivalsText(news.count, messages.count, locale)}
      onClose={() => {
        news.reset();
        messages.reset();
      }}
    />
  );
}
