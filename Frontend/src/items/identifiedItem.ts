import { itemImageRelation, type SirenEntity } from '../api/siren';
import { readIdentifiedCard, type IdentifiedCard } from '../identification/cardIdentification';

/** What a player learns of an item, from its card or from having made it. */
export interface IdentifiedItem extends IdentifiedCard {
  readonly charges: number | null;
}

export function readItem(entity: SirenEntity): IdentifiedItem {
  const charges = entity.properties?.charges;
  return {
    ...readIdentifiedCard(entity, itemImageRelation),
    charges: typeof charges === 'number' ? charges : null,
  };
}
