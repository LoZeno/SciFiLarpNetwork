import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { useLocale } from '../i18n/LocaleProvider';
import { unreadText } from '../networks/unreadText';
import { useSignedInCharacter } from '../signedIn/signedInCharacter';
import { useLostAccess } from '../signedIn/useLostAccess';
import { useNewsFeed } from './useNewsFeed';

/**
 * The Home tile's name with the number of unread stories beside it, which changes as stories start, end or are read
 * (WEBFORM-36). Until the count is known, or when it cannot be read, the tile shows only its name.
 */
export function NewsTileText({ title, href }: { readonly title: string; readonly href: string }) {
  const { t, locale } = useLocale();
  const client = useDeviceApiClient();
  const isLostAccess = useLostAccess(useSignedInCharacter().networkCode);
  const { last } = useNewsFeed(client, href, isLostAccess);
  return last === null ? title : unreadText(title, last.unreadCount, t, locale);
}
