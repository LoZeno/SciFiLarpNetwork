let isWaiting = false;

/** Forgets the request of the story before. */
export function preparePendingAccess(): void {
  isWaiting = false;
}

/** Tells that a hacking access reached the fake server, which leaves it without an answer. */
export function notePendingAccess(): void {
  isWaiting = true;
}

/**
 * Whether the hacking access of `accessPending` has reached the fake server. A story that ends before that leaves the
 * request to the next story's server, where it uses up an interruption meant for that story.
 */
export function isAccessWaiting(): boolean {
  return isWaiting;
}
