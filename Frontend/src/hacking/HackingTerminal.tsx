import { useEffect, useLayoutEffect, useRef, type KeyboardEvent, type RefObject } from 'react';
import { useLocale } from '../i18n/LocaleProvider';
import { fictionalCode } from './fictionalCode';

/**
 * The terminal of the theatrical minigame (CROSSCUT-02). It takes the focus when it becomes active, and shows one more
 * character of prewritten, inert code for each accepted key, never the key itself.
 */
export function HackingTerminal({
  isActive,
  isTooFast,
  prompt,
  typedCount,
  onCharacter,
  ref,
}: {
  readonly isActive: boolean;
  /** Keys are being dropped, because they come faster than the keystroke cap. */
  readonly isTooFast: boolean;
  readonly prompt: string;
  /** How many keys were accepted so far. */
  readonly typedCount: number;
  readonly onCharacter: (character: string) => void;
  /** For a caller that gives the terminal the focus back. */
  readonly ref?: RefObject<HTMLDivElement | null>;
}) {
  const { t } = useLocale();
  const ownRef = useRef<HTMLDivElement>(null);
  const terminal = ref ?? ownRef;
  const viewport = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (isActive) {
      terminal.current?.focus();
    }
  }, [isActive, terminal]);

  useLayoutEffect(() => {
    if (viewport.current !== null) {
      viewport.current.scrollTop = viewport.current.scrollHeight;
    }
  }, [typedCount]);

  function handleKeyDown(event: KeyboardEvent<HTMLElement>) {
    if (
      event.target !== event.currentTarget ||
      event.repeat ||
      event.altKey ||
      event.ctrlKey ||
      event.metaKey ||
      !isTerminalInputKey(event.key)
    ) {
      return;
    }

    event.preventDefault();
    onCharacter(event.key.toUpperCase());
  }

  return (
    <div
      ref={terminal}
      className="hacking-terminal"
      role="group"
      aria-label={t('hacking.terminal')}
      tabIndex={isActive ? 0 : -1} // NOSONAR: it takes typed keys, which needs the focus; the keypad has them as buttons.
      onKeyDown={handleKeyDown}
    >
      <div ref={viewport} className="hacking-code-viewport" aria-hidden="true">
        <pre className="hacking-code">
          {fictionalCode.repeat(Math.ceil(typedCount / fictionalCode.length)).slice(0, typedCount)}
        </pre>
      </div>
      <p className="hacking-terminal-prompt">{prompt}</p>
      <p className="hacking-terminal-cue" role="status">
        {isTooFast ? t('hacking.tooFast') : null}
      </p>
    </div>
  );
}

function isTerminalInputKey(key: string): boolean {
  return /^[a-z0-9']$/i.test(key);
}
