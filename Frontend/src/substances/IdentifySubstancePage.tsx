import { substanceIdentificationRelation } from '../api/siren';
import type { CardKind } from '../identification/cardIdentification';
import { IdentifyCardPage } from '../identification/IdentifyCardPage';
import { readSubstance, type IdentifiedSubstance } from './identifiedSubstance';
import { SubstanceFacts } from './SubstanceFacts';

const substanceCards: CardKind<IdentifiedSubstance> = {
  relation: substanceIdentificationRelation,
  actionName: 'identify-substance',
  cardClass: 'identified-substance',
  words: {
    title: 'substanceIdentification.identifySubstance',
    scan: 'substanceIdentification.scan',
    usedUp: 'substanceIdentification.usedUp',
  },
  read: readSubstance,
  Facts: SubstanceFacts,
};

/**
 * Identify substance: scans a substance card and shows the substance (WEBFORM-20, WEBFORM-21). The server decides who
 * may open the page and which substances the character can read.
 */
export function IdentifySubstancePage() {
  return <IdentifyCardPage kind={substanceCards} />;
}
