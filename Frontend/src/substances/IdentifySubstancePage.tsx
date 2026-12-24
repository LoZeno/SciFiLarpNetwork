import {
  substanceIdentificationRelation,
  substanceImageRelation,
  type SirenEntity,
} from '../api/siren';
import { formatNumber, useLocale } from '../i18n/LocaleProvider';
import {
  readIdentifiedCard,
  unreadable,
  type CardKind,
  type IdentifiedCard,
} from '../identification/cardIdentification';
import { DateFact, Fact } from '../identification/Fact';
import { IdentifyCardPage } from '../identification/IdentifyCardPage';

const roles = ['ingredient', 'medicine', 'toxin', 'drug'] as const;
const useModes = ['inert', 'contact', 'ingestion', 'inhalation', 'injection'] as const;

interface IdentifiedSubstance extends IdentifiedCard {
  readonly role: (typeof roles)[number];
  readonly useMode: (typeof useModes)[number];
  readonly efficacy: number;
}

const substanceCards: CardKind<IdentifiedSubstance> = {
  relation: substanceIdentificationRelation,
  actionName: 'identify-substance',
  words: {
    title: 'substanceIdentification.identifySubstance',
    scan: 'substanceIdentification.scan',
    scanAnother: 'substanceIdentification.scanAnother',
    usedUp: 'substanceIdentification.usedUp',
  },
  read: readSubstance,
  Facts: SubstanceFacts,
};

/**
 * Identify substance: scans a substance card and shows the substance (WEBFORM-20). The server decides who may open the
 * page and which substances the character can read.
 */
export function IdentifySubstancePage() {
  return <IdentifyCardPage kind={substanceCards} />;
}

function SubstanceFacts({ card: substance }: { readonly card: IdentifiedSubstance }) {
  const { t, locale } = useLocale();
  return (
    <>
      <Fact term={t('substances.type')}>{substance.typeName}</Fact>
      <Fact term={t('substances.role')}>{t(`substances.role.${substance.role}`)}</Fact>
      {substance.description !== null && (
        <Fact term={t('substances.description')}>{substance.description}</Fact>
      )}
      {substance.effect !== null && <Fact term={t('substances.effect')}>{substance.effect}</Fact>}
      <Fact term={t('substances.useMode')}>{t(`substances.useMode.${substance.useMode}`)}</Fact>
      <Fact term={t('substances.efficacy')}>{formatNumber(substance.efficacy, locale)}</Fact>
      {substance.expiresOn !== null && (
        <DateFact term={t('substances.expiresOn')} date={substance.expiresOn} />
      )}
    </>
  );
}

function readSubstance(entity: SirenEntity): IdentifiedSubstance {
  const { role: sentRole, useMode: sentUseMode, efficacy } = entity.properties ?? {};
  const role = roles.find((known) => known === sentRole);
  const useMode = useModes.find((known) => known === sentUseMode);
  if (role === undefined || useMode === undefined || typeof efficacy !== 'number') {
    throw unreadable();
  }
  return { ...readIdentifiedCard(entity, substanceImageRelation), role, useMode, efficacy };
}
