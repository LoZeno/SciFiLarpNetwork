import { useEffect, useState } from 'react';
import type { MessageKey } from '../i18n/messages';
import type { MailboxPlace } from './MailboxListPanel';

/** A notice of what the player has just done; `id` tells two notices with the same text apart. */
export interface ShownNotice {
  readonly id: number;
  readonly text: MessageKey;
}

interface PlacedNotice extends ShownNotice {
  readonly at: MailboxPlace;
}

export interface MailboxNotice {
  /** The notice to show at the current place, or `null`. */
  readonly notice: ShownNotice | null;
  /** Shows `text` at the place `at`; it closes when the player goes elsewhere, or by `clear`. */
  readonly show: (text: MessageKey, at: MailboxPlace) => void;
  /** Takes a notice shown at `from` along to `to`, where the page is moved without the player choosing it. */
  readonly move: (from: MailboxPlace, to: MailboxPlace) => void;
  readonly clear: () => void;
}

export function useMailboxNotice(place: MailboxPlace): MailboxNotice {
  const [placed, setPlaced] = useState<PlacedNotice | null>(null);
  const { view, pageNumber, messageId } = place;

  useEffect(() => {
    // The address can change a moment after `show`, so only a move away from the notice's place drops it.
    setPlaced((current) =>
      current !== null && !isSamePlace(current.at, { view, pageNumber, messageId })
        ? null
        : current,
    );
  }, [view, pageNumber, messageId]);

  return {
    notice: placed !== null && isSamePlace(placed.at, place) ? placed : null,
    show: (text, at) => setPlaced((current) => ({ id: (current?.id ?? 0) + 1, text, at })),
    move: (from, to) =>
      setPlaced((current) =>
        current !== null && isSamePlace(current.at, from) ? { ...current, at: to } : current,
      ),
    clear: () => setPlaced(null),
  };
}

export function isSamePlace(first: MailboxPlace, second: MailboxPlace): boolean {
  return (
    first.view === second.view &&
    first.pageNumber === second.pageNumber &&
    first.messageId === second.messageId
  );
}
