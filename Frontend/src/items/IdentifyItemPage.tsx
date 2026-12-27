import { itemIdentificationRelation } from '../api/siren';
import type { CardKind } from '../identification/cardIdentification';
import { IdentifyCardPage } from '../identification/IdentifyCardPage';
import { readItem, type IdentifiedItem } from './identifiedItem';
import { ItemFacts } from './ItemFacts';

const itemCards: CardKind<IdentifiedItem> = {
  relation: itemIdentificationRelation,
  actionName: 'identify-item',
  cardClass: 'identified-item',
  words: {
    title: 'itemIdentification.identifyItem',
    scan: 'itemIdentification.scan',
    usedUp: 'itemIdentification.usedUp',
  },
  read: readItem,
  Facts: ItemFacts,
};

/** Identify item: scans an item card and shows the item, for every signed-in character (WEBFORM-19). */
export function IdentifyItemPage() {
  return <IdentifyCardPage kind={itemCards} />;
}
