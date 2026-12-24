import { useState, type ReactNode } from 'react';
import { LiveUpdatesContext } from '../../src/liveUpdates/liveUpdates';
import { FakeLiveUpdates } from '../../stories/fakeApi/fakeLiveUpdates';

/** Live updates that open and never say anything, for tests of pages that do not depend on them. */
export function QuietLiveUpdates({ children }: { readonly children: ReactNode }) {
  const [live] = useState(() => new FakeLiveUpdates());
  return <LiveUpdatesContext value={live}>{children}</LiveUpdatesContext>;
}
