const quietMs = 300;

/** The notice reads the inbox when it opens, and again when the live connection opens. */
const readsBeforeArrivals = 2;

let inboxReads = 0;
let lastAnswerAt = 0;
let letIn: () => void = () => undefined;

/** Tells that the fake server answered, so `letArrivalsIn` can wait until the page has read everything. */
export function noteAnswer(path: string): void {
  lastAnswerAt = Date.now();
  if (path.endsWith('/inbox')) {
    inboxReads += 1;
  }
}

/** Keeps what the open story's server lets in when its play function asks for it. */
export function prepareArrivals(arrive: () => void): void {
  inboxReads = 0;
  letIn = arrive;
}

/**
 * Lets the story's `arrivals` come in, once the notice has read what was there before: only what arrives later is new
 * to it (SPEC-61). The story's character needs an inbox.
 */
export async function letArrivalsIn(): Promise<void> {
  while (inboxReads < readsBeforeArrivals || Date.now() - lastAnswerAt < quietMs) {
    await new Promise((resolve) => setTimeout(resolve, quietMs / 3));
  }
  letIn();
}
