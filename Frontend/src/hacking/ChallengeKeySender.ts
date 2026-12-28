import { ApiError, type ApiClient } from '../api/client';
import { isRefusal } from '../api/clientRequests';
import { loadChallenge, sendKeys, type HackingChallenge } from './hackingChallenge';

/** How long an answer may take before the player is told, and before the keys are sent again beside it. */
const lateAnswerMs = 3_000;
/** The pause before keys are sent again after a request that failed at once. */
const retryPauseMs = 500;
/** How long the server still takes keys after the end of the time. */
const lateKeysMs = 10_000;
/** A group holds at most the keys of this many seconds at the cap. */
const groupSeconds = 5;

export interface ChallengeListener {
  /** Newer progress, or the end. */
  readonly onAnswer: (challenge: HackingChallenge) => void;
  /** Whether the server has not answered for some seconds. */
  readonly onLate: (isLate: boolean) => void;
  /** The server refused to go on with the challenge, so it is over here. */
  readonly onRefused: (error: ApiError) => void;
  /** The time and the time for late keys are over, and no answer told how the challenge ended. */
  readonly onSilence: () => void;
}

/**
 * Sends the keys of one challenge in numbered groups (CROSSCUT-03, SPEC-64). It keeps every key until the server has
 * taken it, and sends it again as often as needed: the server never plays a number twice.
 */
export class ChallengeKeySender {
  private waiting = '';
  /** The number of the first key in `waiting`. */
  private nextKey: number;
  private isTimeOver = false;
  private isStopped = false;
  /** Whether the latest request may still answer; an earlier one may too, and its answer counts just as much. */
  private isAwaiting = false;
  private latestRequest = 0;
  private lateTimer: ReturnType<typeof setTimeout> | undefined;
  private resendTimer: ReturnType<typeof setTimeout> | undefined;
  private pauseTimer: ReturnType<typeof setTimeout> | undefined;
  private endTimer: ReturnType<typeof setTimeout> | undefined;

  constructor(
    private readonly client: ApiClient,
    private readonly challenge: HackingChallenge,
    private readonly listener: ChallengeListener,
  ) {
    this.nextKey = challenge.nextKey;
  }

  press(key: string): void {
    this.waiting += key;
    this.sendWaiting();
  }

  /** The player can press no more keys: sends those still waiting, and tells the server that there are no others. */
  endTime(): void {
    if (this.isTimeOver || this.isStopped) {
      return;
    }
    this.isTimeOver = true;
    this.endTimer = setTimeout(() => {
      this.stop();
      this.listener.onSilence();
    }, lateKeysMs);
    this.sendWaiting();
  }

  stop(): void {
    this.isStopped = true;
    clearTimeout(this.lateTimer);
    clearTimeout(this.resendTimer);
    clearTimeout(this.pauseTimer);
    clearTimeout(this.endTimer);
  }

  private sendWaiting(): void {
    const { sendKeys: action, maxKeystrokesPerSecond } = this.challenge;
    const hasNothingToSay = this.waiting === '' && !this.isTimeOver;
    if (
      action === null ||
      hasNothingToSay ||
      this.isStopped ||
      this.isAwaiting ||
      this.pauseTimer !== undefined
    ) {
      return;
    }

    const firstKey = this.nextKey;
    const keys = this.waiting.slice(0, groupSeconds * maxKeystrokesPerSecond);
    const noneLeft = this.isTimeOver && keys.length === this.waiting.length;
    this.latestRequest += 1;
    const request = this.latestRequest;
    this.awaitAnswer();
    sendKeys(this.client, action, { firstKey, keys, noneLeft }).then(
      (answer) => this.takeAnswer(answer, firstKey + keys.length),
      (error: unknown) => this.takeFailure(error, request),
    );
  }

  private awaitAnswer(): void {
    this.isAwaiting = true;
    this.lateTimer ??= setTimeout(() => this.listener.onLate(true), lateAnswerMs);
    this.resendTimer = setTimeout(() => {
      this.isAwaiting = false;
      this.sendWaiting();
    }, lateAnswerMs);
  }

  /** @param end The number after the last key of the group that was sent. */
  private takeAnswer(answer: HackingChallenge, end: number): void {
    if (this.isStopped) {
      return;
    }
    this.isAwaiting = false;
    clearTimeout(this.resendTimer);
    clearTimeout(this.lateTimer);
    this.lateTimer = undefined;
    this.listener.onLate(false);

    if (answer.outcome !== 'running') {
      this.stop();
      this.listener.onAnswer(answer);
      return;
    }
    if (answer.nextKey >= this.nextKey) {
      this.waiting = this.waiting.slice(answer.nextKey - this.nextKey);
      this.nextKey = answer.nextKey;
      this.listener.onAnswer(answer);
    }
    if (this.isTimeOver) {
      this.pause(retryPauseMs);
    } else if (answer.nextKey < end) {
      this.pause(1_000 / this.challenge.maxKeystrokesPerSecond);
    } else {
      this.sendWaiting();
    }
  }

  private takeFailure(error: unknown, request: number): void {
    if (this.isStopped) {
      return;
    }
    if (error instanceof ApiError && isRefusal(error) && !isPassing(error)) {
      if (error.code === 'errors.challengeKeysMissing') {
        void this.renumber(request);
      } else {
        this.stop();
        this.listener.onRefused(error);
      }
      return;
    }
    if (request === this.latestRequest) {
      this.isAwaiting = false;
      clearTimeout(this.resendTimer);
      this.pause(
        error instanceof ApiError && error.retryAfterSeconds !== null
          ? error.retryAfterSeconds * 1_000
          : retryPauseMs,
      );
    }
  }

  /** The server knows fewer keys than it had said, so the waiting ones get the numbers it asks for. */
  private async renumber(request: number): Promise<void> {
    try {
      const { nextKey } = await loadChallenge(this.client, this.challenge.href);
      this.nextKey = nextKey;
      this.takeFailure(null, request);
    } catch (error: unknown) {
      this.takeFailure(error, request);
    }
  }

  private pause(ms: number): void {
    clearTimeout(this.pauseTimer);
    this.pauseTimer = setTimeout(() => {
      this.pauseTimer = undefined;
      this.sendWaiting();
    }, ms);
  }
}

/** A refusal that says nothing about the challenge: the same keys can be taken a moment later. */
function isPassing({ status, code }: ApiError): boolean {
  return status === 429 || code === 'errors.concurrentChange';
}
