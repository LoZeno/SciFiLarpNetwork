import type { Headline } from '../news/newsFeed';

/**
 * How many stories the player has not read and had not been shown at `baseline`: stories that started since, and
 * stories edited since, each counted once however often it was edited (SPEC-61).
 */
export function countNewStories(
  baseline: readonly Headline[],
  headlines: readonly Headline[],
): number {
  const knownVersions = new Map(baseline.map(({ storyId, version }) => [storyId, version]));
  return headlines.filter(
    ({ storyId, version, isRead }) => !isRead && version > (knownVersions.get(storyId) ?? 0),
  ).length;
}
