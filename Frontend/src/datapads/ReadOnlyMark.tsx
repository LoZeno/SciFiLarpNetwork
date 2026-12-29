import { useLocale } from '../i18n/LocaleProvider';
import type { DatapadTree } from './datapads';

/** Says that players cannot change the datapad (SPEC-66); a read-write one has no mark. */
export function ReadOnlyMark({ datapad }: { readonly datapad: DatapadTree }) {
  const { t } = useLocale();
  return datapad.isReadWrite ? null : (
    <p className="read-only-mark">{t('datapadReader.readOnly')}</p>
  );
}
