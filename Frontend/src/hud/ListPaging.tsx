import { Link } from 'react-router-dom';
import { formatNumber, useLocale } from '../i18n/LocaleProvider';
import type { MessageKey } from '../i18n/messages';

/** Which page of a list is shown, as the server answered it. */
export interface ListPage {
  readonly pageNumber: number;
  readonly pageCount: number;
  readonly hasPrevious: boolean;
  readonly hasNext: boolean;
}

/**
 * The links to the pages before and after the one shown; nothing for a list of one page.
 * @param linkTo The address of a page, after the path of the screen.
 * @param linkState The location state that every page keeps.
 */
export function ListPaging({
  page: { pageNumber, pageCount, hasPrevious, hasNext },
  linkTo,
  linkState,
}: {
  readonly page: ListPage;
  readonly linkTo: (pageNumber: number) => string;
  readonly linkState?: unknown;
}) {
  const { t, locale } = useLocale();
  if (!hasPrevious && !hasNext) {
    return null;
  }
  const link = (linkedPage: number, text: MessageKey) => (
    <span className="hud-glow">
      <Link className="button button-secondary" to={linkTo(linkedPage)} state={linkState}>
        {t(text)}
      </Link>
    </span>
  );
  return (
    <nav className="list-paging" aria-label={t('mailbox.paging')}>
      {hasPrevious && link(pageNumber - 1, 'mailbox.previousPage')}
      <span>
        {t('mailbox.pageOf')
          .replace('{0}', formatNumber(pageNumber, locale))
          .replace('{1}', formatNumber(pageCount, locale))}
      </span>
      {hasNext && link(pageNumber + 1, 'mailbox.nextPage')}
    </nav>
  );
}
