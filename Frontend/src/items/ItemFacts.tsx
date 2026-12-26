import { formatNumber, useLocale } from '../i18n/LocaleProvider';
import { DateFact, Fact } from '../identification/Fact';
import type { IdentifiedItem } from './identifiedItem';

export function ItemFacts({ card: item }: { readonly card: IdentifiedItem }) {
  const { t, locale } = useLocale();
  return (
    <>
      <Fact term={t('items.type')}>{item.typeName}</Fact>
      {item.description !== null && <Fact term={t('items.description')}>{item.description}</Fact>}
      {item.effect !== null && <Fact term={t('items.effect')}>{item.effect}</Fact>}
      {item.charges !== null && (
        <Fact term={t('items.charges')}>{formatNumber(item.charges, locale)}</Fact>
      )}
      {item.expiresOn !== null && <DateFact term={t('items.expiresOn')} date={item.expiresOn} />}
    </>
  );
}
