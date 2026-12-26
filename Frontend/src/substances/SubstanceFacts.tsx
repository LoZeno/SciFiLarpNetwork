import { formatNumber, useLocale } from '../i18n/LocaleProvider';
import { DateFact, Fact } from '../identification/Fact';
import type { IdentifiedSubstance } from './identifiedSubstance';

export function SubstanceFacts({ card: substance }: { readonly card: IdentifiedSubstance }) {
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
