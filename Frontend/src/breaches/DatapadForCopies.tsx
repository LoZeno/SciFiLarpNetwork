import { useState } from 'react';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { TitledPanel } from '../hud/TitledPanel';
import { Fact } from '../identification/Fact';
import { useLocale } from '../i18n/LocaleProvider';
import { CodeEntry } from '../scanning/CodeEntry';
import { chooseDatapad, type Breach } from './breach';

const words = {
  type: 'networkSignIn.typeCode',
  field: 'breach.datapadCode',
  submit: 'breach.chooseDatapad',
} as const;

/** Where the copies of a breach go: a datapad chosen by the code of its card, scanned or typed, which can change. */
export function DatapadForCopies({
  firstBreach,
  isLostAccess,
}: {
  readonly firstBreach: Breach;
  readonly isLostAccess: (code: string) => boolean;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [breach, setBreach] = useState(firstBreach);
  const { datapadName } = breach;
  return (
    <TitledPanel title={t('breach.datapadForCopies')} className="network-panel">
      {datapadName === null ? (
        <p>{t('breach.noDatapad')}</p>
      ) : (
        <dl className="property-list" aria-live="polite">
          <Fact term={t('breach.chosenDatapad')}>{datapadName}</Fact>
        </dl>
      )}
      <CodeEntry
        words={{
          ...words,
          scan: datapadName === null ? 'datapadReader.scan' : 'breach.scanAnotherDatapad',
        }}
        request={(code) => chooseDatapad(client, breach, code)}
        isLostAccess={isLostAccess}
        onAnswered={setBreach}
      />
    </TitledPanel>
  );
}
