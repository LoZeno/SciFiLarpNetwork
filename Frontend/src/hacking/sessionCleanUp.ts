import { useSessionState } from '../signedIn/sessionMemory';

/**
 * What the challenge panels that have gone still have to finish. It lasts as long as the session, because a character
 * has one challenge at a time, on whatever page.
 */
export class SessionCleanUp {
  private pending: Promise<unknown> = Promise.resolve();

  /** Resolves once no panel that has gone can change a challenge any more. */
  get done(): Promise<unknown> {
    return this.pending;
  }

  /** @param finishing Never rejects. */
  add(finishing: Promise<unknown>): void {
    this.pending = Promise.all([this.pending, finishing]);
  }
}

export function useSessionCleanUp(): SessionCleanUp {
  const [cleanUp] = useSessionState('hacking.cleanUp', () => new SessionCleanUp());
  return cleanUp;
}
