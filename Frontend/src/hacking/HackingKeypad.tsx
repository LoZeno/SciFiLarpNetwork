import { useState, type KeyboardEvent, type ReactNode } from 'react';
import { useLocale } from '../i18n/LocaleProvider';

const keypadCharacters = [...'ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789'];

/** A browser presses a button again and again while Enter is held on it. */
function ignoreHeldKey(event: KeyboardEvent) {
  if (event.repeat && event.key === 'Enter') {
    event.preventDefault();
  }
}

/** The keys of the theatrical minigame as buttons, shown on request; `children` come before the button that shows them. */
export function HackingKeypad({
  isActive,
  onCharacter,
  children,
}: {
  readonly isActive: boolean;
  readonly onCharacter: (character: string) => void;
  readonly children?: ReactNode;
}) {
  const { t } = useLocale();
  const [isShown, setIsShown] = useState(false);
  return (
    <>
      <div className="hacking-actions">
        {children}
        <button
          className="button button-secondary"
          type="button"
          aria-expanded={isShown}
          disabled={!isActive}
          onClick={() => setIsShown((current) => !current)}
        >
          {isShown ? t('hacking.hideKeypad') : t('hacking.showKeypad')}
        </button>
      </div>

      {isShown && isActive && (
        <div
          className="hacking-keypad"
          role="group"
          aria-label={t('hacking.keypad')}
          onKeyDown={ignoreHeldKey}
        >
          {keypadCharacters.map((character) => (
            <button
              className="hacking-key"
              type="button"
              key={character}
              aria-label={t('hacking.pressKey').replace('{0}', character)}
              onClick={() => onCharacter(character)}
            >
              {character}
            </button>
          ))}
        </div>
      )}
    </>
  );
}
