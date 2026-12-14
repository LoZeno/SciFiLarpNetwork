import { describe, expect, it } from 'vitest';
import { globalsChangedSince } from '../../stories/support/playerStory';

describe('globalsChangedSince', () => {
  it('reports no change the first time a story is shown', () => {
    expect(globalsChangedSince('first-view', 'en-blue')).toBe(false);
  });

  it('reports no change when a story is shown again with the same globals', () => {
    globalsChangedSince('same-globals', 'en-blue');

    expect(globalsChangedSince('same-globals', 'en-blue')).toBe(false);
  });

  it('reports a change when the toolbar globals differ from the last ones shown', () => {
    globalsChangedSince('new-language', 'en-blue');

    expect(globalsChangedSince('new-language', 'it-blue')).toBe(true);
  });

  it('keeps the globals of each story apart', () => {
    globalsChangedSince('story-a', 'en-blue');

    expect(globalsChangedSince('story-b', 'it-red')).toBe(false);
  });
});
