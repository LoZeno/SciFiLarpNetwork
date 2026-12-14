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

  it('reports a change when the toolbar globals change while the story is shown', () => {
    globalsChangedSince('new-language', 'en-blue');

    expect(globalsChangedSince('new-language', 'it-blue')).toBe(true);
  });

  it('reports no change when another story opens with other globals', () => {
    globalsChangedSince('story-a', 'en-blue');

    expect(globalsChangedSince('story-b', 'it-red')).toBe(false);
  });

  it('reports no change when returning to a story after the toolbar changed on another', () => {
    globalsChangedSince('story-c', 'en-blue');
    globalsChangedSince('story-d', 'en-blue');
    globalsChangedSince('story-d', 'it-blue');

    expect(globalsChangedSince('story-c', 'it-blue')).toBe(false);
  });
});
