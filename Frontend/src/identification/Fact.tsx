import type { ReactNode } from 'react';
import { formatDate, useLocale } from '../i18n/LocaleProvider';

export function Fact({ term, children }: { readonly term: string; readonly children: ReactNode }) {
  return (
    <div className="property-row">
      <dt>{term}</dt>
      <dd>{children}</dd>
    </div>
  );
}

/** @param date A date without a time, such as `2027-05-01`. */
export function DateFact({ term, date }: { readonly term: string; readonly date: string }) {
  const { locale } = useLocale();
  return (
    <Fact term={term}>
      <time dateTime={date}>{formatDate(localDay(date), locale)}</time>
    </Fact>
  );
}

/** Midnight of the day on this device: a date alone is read as UTC, which is the day before west of Greenwich. */
function localDay(date: string): Date {
  return new Date(`${date}T00:00:00`);
}
