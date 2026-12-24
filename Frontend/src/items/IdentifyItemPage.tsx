import { itemIdentificationRelation, itemImageRelation, type SirenEntity } from '../api/siren';
import { formatNumber, useLocale } from '../i18n/LocaleProvider';
import {
  readIdentifiedCard,
  type CardKind,
  type IdentifiedCard,
} from '../identification/cardIdentification';
import { DateFact, Fact } from '../identification/Fact';
import { IdentifyCardPage } from '../identification/IdentifyCardPage';

interface IdentifiedItem extends IdentifiedCard {
  readonly charges: number | null;
}

const itemCards: CardKind<IdentifiedItem> = {
  relation: itemIdentificationRelation,
  actionName: 'identify-item',
  words: {
    title: 'itemIdentification.identifyItem',
    scan: 'itemIdentification.scan',
    scanAnother: 'itemIdentification.scanAnother',
    usedUp: 'itemIdentification.usedUp',
  },
  read: readItem,
  Facts: ItemFacts,
};

/** Identify item: scans an item card and shows the item, for every signed-in character (WEBFORM-19). */
export function IdentifyItemPage() {
  return <IdentifyCardPage kind={itemCards} />;
}

function ItemFacts({ card: item }: { readonly card: IdentifiedItem }) {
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

function readItem(entity: SirenEntity): IdentifiedItem {
  const charges = entity.properties?.charges;
  return {
    ...readIdentifiedCard(entity, itemImageRelation),
    charges: typeof charges === 'number' ? charges : null,
  };
}
