import { useRef, useState } from 'react';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { useReadAgainWhenDue } from '../news/useReadAgainWhenDue';
import { loadBreachNews, type BreachNews } from './breachNews';
import { useBreachLoad } from './useBreachLoad';

/**
 * The active stories of the breached network, read again when the server said that a story starts or ends. The last ones
 * read stay meanwhile.
 * @param rereads Counts what else makes it read them again.
 */
export function useBreachNews(href: string, isLostAccess: (code: string) => boolean, rereads = 0) {
  const client = useDeviceApiClient();
  const [ownRereads, setOwnRereads] = useState(0);
  const attempt = ownRereads + rereads;
  const load = useBreachLoad(() => loadBreachNews(client, href), attempt, isLostAccess);
  const last = useRef<BreachNews | null>(null);
  if (load.state === 'loaded') {
    last.current = load.value;
  }
  const readAgain = () => setOwnRereads((count) => count + 1);
  useReadAgainWhenDue(load, attempt, readAgain);
  return {
    news: last.current,
    failure: load.state === 'failed' ? load.code : null,
    readAgain,
  };
}
