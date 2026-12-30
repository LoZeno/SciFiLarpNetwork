import { useEffect, useRef } from 'react';
import { focusQuietly } from '../hud/focusPanel';
import { HudField } from '../hud/HudField';
import { durationText } from '../i18n/durationText';
import { useLocale } from '../i18n/LocaleProvider';
import type { MessageKey } from '../i18n/messages';
import type { EncryptionChoice } from './encryptionGame';

/** Chooses the level to give, each with the shortest time its minigame takes. */
export function EncryptionLevelField({
  label = 'computer.levelGiven',
  choices,
  level,
  isFixed = false,
  takesFocus = false,
  onChange,
}: {
  readonly label?: MessageKey;
  readonly choices: readonly EncryptionChoice[];
  readonly level: number;
  /** The encrypted folder it goes into sets the only level. */
  readonly isFixed?: boolean;
  /** For a field that takes the place of the button that was pressed. */
  readonly takesFocus?: boolean;
  readonly onChange: (level: number) => void;
}) {
  const { t } = useLocale();
  const field = useRef<HTMLSelectElement>(null);

  useEffect(() => {
    if (takesFocus && field.current !== null) {
      focusQuietly(field.current);
    }
  }, [takesFocus]);

  return (
    <>
      {isFixed && <p>{t('encryption.levelFixed')}</p>}
      <HudField label={t(label)}>
        <select
          ref={field}
          value={level}
          onChange={(event) => onChange(Number(event.currentTarget.value))}
        >
          {choices.map((choice) => (
            <option key={choice.level} value={choice.level}>
              {t('computer.levelChoice')
                .replace('{0}', String(choice.level))
                .replace('{1}', durationText(t, choice.seconds))}
            </option>
          ))}
        </select>
      </HudField>
    </>
  );
}
