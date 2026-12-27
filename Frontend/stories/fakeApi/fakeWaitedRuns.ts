export interface FakeWaitedRun<Result> {
  readonly id: string;
  readonly requestId: string;
  readonly startedAtUtc: string;
  readonly endsAtMs: number;
  readonly result: Result;
  readonly isStopped: boolean;
}

/** What one character waits for on the server: one run at a time, whose result is fixed when it starts. */
export class FakeWaitedRuns<Result> {
  private current: FakeWaitedRun<Result> | null = null;
  private count = 0;

  /** @param clockAheadMs How far the server's clock is ahead of this device's. */
  constructor(
    private readonly name: string,
    private readonly waitSeconds: number,
    private readonly clockAheadMs = 0,
  ) {}

  /** Starts a run, or returns the one that this request started. */
  start(requestId: string, result: Result): FakeWaitedRun<Result> {
    if (this.current?.requestId === requestId) {
      return this.current;
    }
    this.count += 1;
    const run = {
      id: `${this.name}-${this.count}`,
      requestId,
      startedAtUtc: new Date(Date.now() + this.clockAheadMs).toISOString(),
      endsAtMs: performance.now() + this.waitSeconds * 1000,
      result,
      isStopped: false,
    };
    this.current = run;
    return run;
  }

  /** @returns `null` for a run that was stopped or replaced. */
  find(id: string | undefined): FakeWaitedRun<Result> | null {
    const run = this.current;
    return run === null || run.id !== id || run.isStopped ? null : run;
  }

  secondsLeft({ endsAtMs }: FakeWaitedRun<Result>): number {
    return Math.max(0, Math.ceil((endsAtMs - performance.now()) / 1000));
  }

  /** Stops the run, unless it is complete. */
  stop(): void {
    if (this.current !== null && this.secondsLeft(this.current) > 0) {
      this.current = { ...this.current, isStopped: true };
    }
  }
}
