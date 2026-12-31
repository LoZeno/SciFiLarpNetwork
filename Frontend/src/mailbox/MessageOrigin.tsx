import { formatDateTime, useLocale } from '../i18n/LocaleProvider';
import type { MailboxView } from './mailbox';

interface Origin {
  readonly view: MailboxView;
  /** The sender in the Inbox view, or the recipients in the Sent view. */
  readonly addresses: readonly string[];
  readonly sentAtUtc: string;
}

/** Says who sent a message, or whom it went to. */
export function useAddressText(): (view: MailboxView, addresses: readonly string[]) => string {
  const { t } = useLocale();
  return (view, addresses) =>
    t(view === 'inbox' ? 'messages.from' : 'mailbox.to').replace('{0}', () => addresses.join(', '));
}

/** The line of a message in a list that says who is on the other side, and when it was sent. */
export function MessageRowOrigin({ view, addresses, sentAtUtc }: Origin) {
  const { locale } = useLocale();
  const addressText = useAddressText();
  return (
    <span className="mailbox-row-details">
      <span className="mailbox-row-address">{addressText(view, addresses)}</span>
      <time dateTime={sentAtUtc}>{formatDateTime(new Date(sentAtUtc), locale)}</time>
    </span>
  );
}

/** The same above the text of an open message. */
export function OpenMessageOrigin({ view, addresses, sentAtUtc }: Origin) {
  const { t, locale } = useLocale();
  const addressText = useAddressText();
  const [sentBefore, sentAfter = ''] = t('messages.sentAt').split('{0}');
  return (
    <>
      <p className="mailbox-address">{addressText(view, addresses)}</p>
      <p>
        {sentBefore}
        <time dateTime={sentAtUtc}>{formatDateTime(new Date(sentAtUtc), locale)}</time>
        {sentAfter}
      </p>
    </>
  );
}
