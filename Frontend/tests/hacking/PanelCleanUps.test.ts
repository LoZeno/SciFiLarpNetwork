import { describe, expect, it, vi } from 'vitest';
import type { TargetOutcome } from '../../src/hacking/hackingChallenge';
import { PanelCleanUps } from '../../src/hacking/PanelCleanUps';
import { SessionCleanUp } from '../../src/hacking/sessionCleanUp';

function settle() {
  return new Promise((resolve) => setTimeout(resolve));
}

describe('PanelCleanUps', () => {
  it('finishes nothing for a panel that is put back at once', async () => {
    const cleanUps = new PanelCleanUps(new SessionCleanUp(), () => undefined);
    const panel = {};
    const finish = vi.fn(() => Promise.resolve<TargetOutcome>('notOpened'));
    cleanUps.enter(panel);
    cleanUps.leave(panel, finish);
    cleanUps.enter(panel);
    await settle();
    expect(finish).not.toHaveBeenCalled();
  });

  it.each<[TargetOutcome, TargetOutcome, TargetOutcome]>([
    ['opened', 'notOpened', 'opened'],
    ['notOpened', 'opened', 'opened'],
    ['unknown', 'opened', 'opened'],
    ['unknown', 'notOpened', 'unknown'],
    ['notOpened', 'notOpened', 'notOpened'],
  ])('tells of a panel with %s and one with %s as %s', async (first, second, told) => {
    const onGone = vi.fn();
    const cleanUps = new PanelCleanUps(new SessionCleanUp(), onGone);
    for (const outcome of [first, second]) {
      const panel = {};
      cleanUps.enter(panel);
      cleanUps.leave(panel, () => Promise.resolve(outcome));
    }
    await settle();
    expect(onGone.mock.calls).toEqual([[told]]);
  });

  it('forgets what it has told', async () => {
    const onGone = vi.fn();
    const cleanUps = new PanelCleanUps(new SessionCleanUp(), onGone);
    for (const outcome of ['opened', 'notOpened'] as const) {
      const panel = {};
      cleanUps.enter(panel);
      cleanUps.leave(panel, () => Promise.resolve(outcome));
      await settle();
    }
    expect(onGone.mock.calls).toEqual([['opened'], ['notOpened']]);
  });
});
