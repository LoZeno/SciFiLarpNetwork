import type { TargetOutcome } from './hackingChallenge';
import type { SessionCleanUp } from './sessionCleanUp';

const nothingLeft: Promise<TargetOutcome> = Promise.resolve('notOpened');

/**
 * Keeps the panels of a layer apart from those before them, also from those of other pages. A panel that has gone may
 * still have a challenge to give up, so the next one waits for that before it starts one; else the old panel could end
 * the game of the new one.
 */
export class PanelCleanUps {
  private pending = nothingLeft;
  private shown: object | null = null;

  /** @param onGone Told once what all panels since its last call did, when none is shown or still finishing. */
  constructor(
    private readonly session: SessionCleanUp,
    private readonly onGone: (outcome: TargetOutcome) => void,
  ) {}

  /** Resolves once no earlier panel can change a challenge any more. */
  get done(): Promise<unknown> {
    return this.session.done;
  }

  /** @param panel Always the same object for one panel. */
  enter(panel: object): void {
    this.shown = panel;
  }

  /** @param finish Ends what the panel has left open; it never rejects. */
  leave(panel: object, finish: () => Promise<TargetOutcome>): void {
    this.shown = null;
    // React's strict mode takes a panel away and puts it back at once, which is no leaving.
    const finishing = Promise.resolve().then(() => (this.shown === panel ? nothingLeft : finish()));
    this.session.add(finishing);
    void this.add(finishing);
  }

  private async add(finishing: Promise<TargetOutcome>): Promise<void> {
    const all = Promise.all([this.pending, finishing]).then(mostOpen);
    this.pending = all;
    const outcome = await all;
    if (this.pending === all && this.shown === null) {
      this.pending = nothingLeft;
      this.onGone(outcome);
    }
  }
}

function mostOpen(outcomes: readonly TargetOutcome[]): TargetOutcome {
  return (['opened', 'unknown'] as const).find((one) => outcomes.includes(one)) ?? 'notOpened';
}
