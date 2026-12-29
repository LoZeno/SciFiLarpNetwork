import { useEffect, useRef } from 'react';
import { focusQuietly } from '../hud/focusPanel';
import { HudField } from '../hud/HudField';
import { durationText } from '../i18n/durationText';
import { useLocale } from '../i18n/LocaleProvider';
import type { MessageKey } from '../i18n/messages';
import { shortestSeconds, type EncryptionPace } from './encryptionGame';

/** Chooses the level to give, each with the shortest time its minigame takes. */
export function EncryptionLevelField({
  label = 'computer.levelGiven',
  lowestLevel = 1,
  highestLevel,
  pace,
  level,
  takesFocus = false,
  onChange,
}: {
  readonly label?: MessageKey;
  readonly lowestLevel?: number;
  readonly highestLevel: number;
  readonly pace: EncryptionPace;
  readonly level: number;
  /** For a field that takes the place of the button that was pressed. */
  readonly takesFocus?: boolean;
  readonly onChange: (level: number) => void;
}) {
  const { t } = useLocale();
  const levels = Array.from(
    { length: highestLevel - lowestLevel + 1 },
    (_, index) => lowestLevel + index,
  );
  const field = useRef<HTMLSelectElement>(null);

  useEffect(() => {
    if (takesFocus && field.current !== null) {
      focusQuietly(field.current);
    }
  }, [takesFocus]);

  return (
    <HudField label={t(label)}>
      <select
        ref={field}
        value={level}
        onChange={(event) => onChange(Number(event.currentTarget.value))}
      >
        {levels.map((choice) => (
          <option key={choice} value={choice}>
            {t('computer.levelChoice')
              .replace('{0}', String(choice))
              .replace('{1}', durationText(t, shortestSeconds(pace, choice)))}
          </option>
        ))}
      </select>
    </HudField>
  );
}
