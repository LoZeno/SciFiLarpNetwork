import { useEffect, useState } from 'react';
import type { MessageKey } from '../i18n/messages';
import type { MailboxPlace } from './MailboxListPanel';

/** How long a notice such as "Your message was sent." stays before it closes by itself. */
export const noticeDurationMs = 6_000;

interface ShownNotice {
  readonly key: MessageKey;
  readonly at: MailboxPlace;
}

export interface MailboxNotice {
  /** The notice to show at the current place, or `null`. */
  readonly notice: MessageKey | null;
  /** Shows `key` at the place `at`; it closes when the player goes elsewhere or after {@link noticeDurationMs}. */
  readonly show: (key: MessageKey, at: MailboxPlace) => void;
  readonly clear: () => void;
}

export function useMailboxNotice(place: MailboxPlace): MailboxNotice {
  const [shown, setShown] = useState<ShownNotice | null>(null);
  const isHere = shown !== null && isSamePlace(shown.at, place);
  const { view, pageNumber, messageId } = place;

  useEffect(() => {
    // The address can change a moment after `show`, so only a move away from the notice's place drops it.
    setShown((current) =>
      current !== null && !isSamePlace(current.at, { view, pageNumber, messageId })
        ? null
        : current,
    );
  }, [view, pageNumber, messageId]);

  useEffect(() => {
    if (shown === null) {
      return undefined;
    }
    const timer = setTimeout(() => setShown(null), noticeDurationMs);
    return () => clearTimeout(timer);
  }, [shown]);

  return {
    notice: isHere ? shown.key : null,
    show: (key, at) => setShown({ key, at }),
    clear: () => setShown(null),
  };
}

function isSamePlace(first: MailboxPlace, second: MailboxPlace): boolean {
  return (
    first.view === second.view &&
    first.pageNumber === second.pageNumber &&
    first.messageId === second.messageId
  );
}
