import { HudField } from '../hud/HudField';
import { useLocale } from '../i18n/LocaleProvider';
import type { StorageDestination } from './storageTree';

const topValue = '';

/** Chooses the folder a folder or file goes into; the first choice is the top of the Storage. */
export function DestinationField({
  destinations,
  value,
  disabled,
  onChange,
}: {
  readonly destinations: readonly StorageDestination[];
  readonly value: string | null;
  readonly disabled: boolean;
  readonly onChange: (folderId: string | null) => void;
}) {
  const { t } = useLocale();
  return (
    <HudField label={t('storage.folder')}>
      <select
        value={value ?? topValue}
        disabled={disabled}
        onChange={(event) => {
          const chosen = event.currentTarget.value;
          onChange(chosen === topValue ? null : chosen);
        }}
      >
        {destinations.map((destination) => (
          <option key={destination.folderId ?? topValue} value={destination.folderId ?? topValue}>
            {`${'\u00a0\u00a0'.repeat(destination.depth)}${destination.name}`}
          </option>
        ))}
      </select>
    </HudField>
  );
}
