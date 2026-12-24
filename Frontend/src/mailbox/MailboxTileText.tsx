import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { formatNumber, useLocale } from '../i18n/LocaleProvider';
import { translatePlural, type Locale } from '../i18n/messages';
import { useSignedInCharacter } from '../signedIn/signedInCharacter';
import { useLostAccess } from '../signedIn/useLostAccess';
import { useMailbox } from './useMailbox';

/**
 * The Home tile's name with the mailbox's unread count beside it, kept up to date by the live updates (WEBFORM-38).
 * Until the count is known, or when it cannot be read, the tile shows only its name.
 */
export function MailboxTileText({
  title,
  href,
}: {
  readonly title: string;
  readonly href: string;
}) {
  const { t, locale } = useLocale();
  const client = useDeviceApiClient();
  const isLostAccess = useLostAccess(useSignedInCharacter().networkCode);
  const { last } = useMailbox(client, href, isLostAccess);
  return last === null ? title : unreadText(title, last.unreadCount, t, locale);
}

/** The shared tile text of an area that can have something unread, such as “Messages: 3 unread”. */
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
