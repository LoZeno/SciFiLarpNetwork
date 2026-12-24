import { formatNumber } from '../i18n/LocaleProvider';
import { translatePlural, type Locale } from '../i18n/messages';

/** The shared Home tile text of an area that can have something unread, such as “Messages: 3 unread” (WEBFORM-38). */
export function unreadText(
  title: string,
  count: number,
  t: (key: string) => string,
  locale: Locale,
): string {
  return (
    count === 0
      ? t('characterHome.noUnread')
      : translatePlural(locale, 'characterHome.unread', count)
  )
    .replace('{0}', title)
    .replace('{1}', formatNumber(count, locale));
}
