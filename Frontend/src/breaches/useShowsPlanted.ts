import { useSessionState } from '../signedIn/sessionMemory';

/** Whether the news says that the hacker's story is online. The page that plants it sets this before the news opens. */
export function useShowsPlanted() {
  return useSessionState('breach.showsPlanted', () => false);
}
