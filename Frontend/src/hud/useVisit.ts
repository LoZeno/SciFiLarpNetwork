import { useState } from 'react';

/**
 * Numbers the visits to what a stage shows, for use in its key; the next one shown has the number after it. Something
 * the player returns to while it still collapses counts as a new visit, so that it opens afresh: what was typed or
 * chosen in it before is gone, as if it had finished collapsing.
 */
export function useVisit(isLeaving: boolean): number {
  const [visit, setVisit] = useState({ number: 0, isLeaving });
  if (visit.isLeaving !== isLeaving) {
    setVisit({ number: isLeaving ? visit.number : visit.number + 1, isLeaving });
  }
  return visit.number;
}
