import type { ApiClient } from '../api/client';
import { useNewsFeed } from '../news/useNewsFeed';
import type { NewArrivals } from './newArrivals';
import { countNewStories } from './newStories';
import { useBaseline } from './useBaseline';

/** Lost access is left to the page shown and to the live connection, which both notice it too. */
const leaveToFrame = () => false;

/** The news that started or was edited since the page frame opened or `reset`, and is still unread. */
export function useNewStories(client: ApiClient, feedHref: string | null): NewArrivals {
  const headlines = useNewsFeed(client, feedHref, leaveToFrame).last?.headlines ?? null;
  const [baseline, reset] = useBaseline('arrivals.news', headlines);
  return {
    count: baseline === null || headlines === null ? 0 : countNewStories(baseline, headlines),
    reset,
  };
}
