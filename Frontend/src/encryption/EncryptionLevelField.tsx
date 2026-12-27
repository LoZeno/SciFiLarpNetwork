import { useEffect, useRef } from 'react';
import { focusQuietly } from '../hud/focusPanel';
import { HudField } from '../hud/HudField';
import { durationText } from '../i18n/durationText';
import { useLocale } from '../i18n/LocaleProvider';
import { shortestSeconds } from './encryptionGame';
import type { OpenedEncryptionRequest } from './encryptionRequest';

/** Chooses the level the helper gives, up to their own, each with the shortest time its minigame takes. */
export function EncryptionLevelField({
  request: { highestLevel, pace },
  level,
  takesFocus = false,
  onChange,
}: {
  readonly request: OpenedEncryptionRequest;
  readonly level: number;
  /** For a field that takes the place of the button that was pressed. */
  readonly takesFocus?: boolean;
  readonly onChange: (level: number) => void;
}) {
  const { t } = useLocale();
  const levels = Array.from({ length: highestLevel }, (_, index) => index + 1);
  const field = useRef<HTMLSelectElement>(null);

  useEffect(() => {
    if (takesFocus && field.current !== null) {
      focusQuietly(field.current);
    }
  }, [takesFocus]);

  return (
    <HudField label={t('computer.levelGiven')}>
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
