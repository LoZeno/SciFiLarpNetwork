import { substanceImageRelation, type SirenEntity } from '../api/siren';
import {
  readIdentifiedCard,
  unreadable,
  type IdentifiedCard,
} from '../identification/cardIdentification';

const roles = ['ingredient', 'medicine', 'toxin', 'drug'] as const;
const useModes = ['inert', 'contact', 'ingestion', 'inhalation', 'injection'] as const;

/** What a player learns of a substance, from its card or from having made it. */
export interface IdentifiedSubstance extends IdentifiedCard {
  readonly role: (typeof roles)[number];
  readonly useMode: (typeof useModes)[number];
  readonly efficacy: number;
}

export function readSubstance(entity: SirenEntity): IdentifiedSubstance {
  const { role: sentRole, useMode: sentUseMode, efficacy } = entity.properties ?? {};
  const role = roles.find((known) => known === sentRole);
  const useMode = useModes.find((known) => known === sentUseMode);
  if (role === undefined || useMode === undefined || typeof efficacy !== 'number') {
    throw unreadable();
  }
  return { ...readIdentifiedCard(entity, substanceImageRelation), role, useMode, efficacy };
}
