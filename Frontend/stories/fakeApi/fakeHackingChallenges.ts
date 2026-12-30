import type { Interruption } from './fakeContacts';
import { errorResponse, sirenResponse } from './sirenResources';

export const hackingChallengesPath = '/api/v1/device/hacking-challenges';

/** The one character that counts as a hit in every fake challenge. */
export const fakeHitKey = 'A';

const savedKeySeconds = 10;

export interface FakeHackingChallengesOptions {
  readonly secondsLeft?: number;
  readonly requiredHits?: number;
  readonly maxKeystrokesPerSecond?: number;
  /** The wait after a failure; none when 0. */
  readonly cooldownSeconds?: number;
  /** The wait a target is already in when the story opens. */
  readonly startsInCooldown?: number;
  /** What each plug code does; any other code is unknown. */
  readonly plugs?: Readonly<Record<string, 'works' | 'guarantee' | `errors.${string}`>>;
  /** The target has no protection, so a start opens it at once. */
  readonly isUnprotected?: boolean;
  /** The target changed during the game, so winning it is refused. */
  readonly targetChanges?: boolean;
  /** A challenge on this target that was started before the page was loaded. */
  readonly running?: { readonly target: string; readonly targetId: string };
}

type Outcome = 'running' | 'succeeded' | 'failed';

interface Challenge {
  readonly id: string;
  readonly target: string;
  readonly targetId: string;
  readonly startedAt: number;
  hits: number;
  nextKey: number;
  /** The second of the challenge up to which the allowance is spent. */
  keysCountedUpTo: number;
  outcome: Outcome;
}

type Values = Readonly<Record<string, unknown>>;

/** The server's hacking challenges (CROSSCUT-03), timed by a clock of its own and never by the device's date. */
export class FakeHackingChallenges {
  private readonly challenges: Challenge[] = [];
  private readonly starts = new Map<string, Challenge | 'opened' | 'closed'>();
  private readonly interruptions = new Map<string, Interruption[]>();
  private cooldownEndsAt: number;
  private onOpened: (targetId: string) => void = () => undefined;
  private onFailed: (targetId: string, cooldownSeconds: number) => void = () => undefined;

  constructor(
    private readonly options: FakeHackingChallengesOptions = {},
    private readonly now: () => number = () => performance.now(),
  ) {
    this.cooldownEndsAt = now() + (options.startsInCooldown ?? 0) * 1000;
    if (options.running !== undefined) {
      this.begin(options.running.target, options.running.targetId);
    }
  }

  /** Interrupts the next request with this method and route after the challenges address, such as `POST /:id/keys`. */
  interrupt(request: string, interruption: Interruption): this {
    this.interruptions.set(request, [...(this.interruptions.get(request) ?? []), interruption]);
    return this;
  }

  /** What a success opens, such as an item of the fake datapads. */
  whenOpened(open: (targetId: string) => void): void {
    this.onOpened = open;
  }

  /** What a failure makes wait, such as a node of the fake breaches. */
  whenFailed(fail: (targetId: string, cooldownSeconds: number) => void): void {
    this.onFailed = fail;
  }

  get hits(): number {
    return this.challenges.at(-1)?.hits ?? 0;
  }

  get wasStarted(): boolean {
    return this.challenges.length > 0;
  }

  get isRunning(): boolean {
    return this.running !== undefined;
  }

  /** Forgets the last key and its hit, as a server does that lost its latest change. */
  forgetLastHit(): void {
    const challenge = this.challenges.at(-1);
    if (challenge !== undefined) {
      challenge.nextKey -= 1;
      challenge.hits -= 1;
    }
  }

  /** @throws a `TypeError`, as `fetch` does, when the request or its answer is lost. */
  answer(method: string, path: string, body: unknown): Response {
    const route = path.slice(hackingChallengesPath.length);
    const id = /^\/(challenge-\d+)/.exec(route)?.[1];
    const request = `${method} ${id === undefined ? route : route.replace(id, ':id')}`.trim();
    const interruption = this.interruptions.get(request)?.shift();
    if (typeof interruption === 'object') {
      return refusal(interruption);
    }
    if (interruption === 'requestLost') {
      throw new TypeError('Failed to fetch');
    }
    const answer = this.carryOut(request, id, (body ?? {}) as Values);
    if (interruption === 'answerLost') {
      throw new TypeError('Failed to fetch');
    }
    return answer;
  }

  private carryOut(request: string, id: string | undefined, values: Values): Response {
    this.endOverdue();
    switch (request) {
      case 'GET':
        return sirenResponse(this.collection());
      case 'POST':
        return this.start(values);
      case 'POST /closed-requests':
        return this.closeStart(String(values.requestId));
    }
    const challenge = this.challenges.find((known) => known.id === id);
    if (challenge === undefined) {
      return errorResponse(404, 'errors.notFound');
    }
    switch (request) {
      case 'GET /:id':
        return this.show(challenge);
      case 'POST /:id/keys':
        return this.play(challenge, values);
      case 'POST /:id/give-up':
        if (challenge.outcome === 'running') {
          this.fail(challenge);
        }
        return this.show(challenge);
      default:
        return errorResponse(404, 'errors.notFound');
    }
  }

  private start(values: Values): Response {
    const requestId = String(values.requestId);
    const known = this.starts.get(requestId);
    if (known !== undefined) {
      return known === 'closed'
        ? errorResponse(409, 'errors.requestCancelled')
        : this.startAnswer(known);
    }
    if (this.running !== undefined) {
      return errorResponse(409, 'errors.challengeRunning');
    }
    const wait = this.secondsUntil(this.cooldownEndsAt);
    if (wait > 0) {
      return refusal({ status: 409, code: 'errors.challengeCooldown', retryAfterSeconds: wait });
    }
    const code = normalized(values.plugCode);
    const plug = code === '' ? 'works' : (this.plugs.get(code) ?? 'errors.plugUnknown');
    if (plug.startsWith('errors.')) {
      return errorResponse(409, plug);
    }
    const started =
      this.options.isUnprotected === true
        ? 'opened'
        : this.begin(String(values.target), String(values.targetId));
    if (started !== 'opened' && plug === 'guarantee') {
      started.hits = this.requiredHits;
      this.succeed(started);
    }
    if (started === 'opened') {
      this.onOpened(String(values.targetId));
    }
    this.starts.set(requestId, started);
    return this.startAnswer(started);
  }

  private startAnswer(started: Challenge | 'opened'): Response {
    return started === 'opened' ? new Response(null, { status: 204 }) : this.show(started, 201);
  }

  private closeStart(requestId: string): Response {
    const started = this.starts.get(requestId);
    if (started === undefined) {
      this.starts.set(requestId, 'closed');
    }
    const challenge = typeof started === 'object' ? started : undefined;
    return sirenResponse({
      class: ['closed-hacking-challenge-start'],
      properties: {
        succeeded: started !== undefined && started !== 'closed',
        ...(challenge === undefined ? {} : { challengeId: challenge.id }),
      },
      links: [
        { rel: ['collection'], href: hackingChallengesPath },
        ...(challenge === undefined ? [] : [{ rel: ['item'], href: hrefOf(challenge) }]),
      ],
      ...(challenge === undefined ? {} : { actions: [giveUpAction(challenge)] }),
    });
  }

  /** Never plays a key twice, and takes only as many as the cap allows by now. */
  private play(challenge: Challenge, values: Values): Response {
    if (challenge.outcome !== 'running') {
      return this.show(challenge);
    }
    const firstKey = Number(values.firstKey);
    if (firstKey > challenge.nextKey) {
      return errorResponse(409, 'errors.challengeKeysMissing');
    }
    const fresh = [...String(values.keys)].slice(challenge.nextKey - firstKey);
    const taken = fresh.slice(0, this.allowance(challenge));
    challenge.keysCountedUpTo =
      this.countedFrom(challenge) + taken.length / this.maxKeystrokesPerSecond;
    for (const key of taken) {
      challenge.nextKey += 1;
      if (key.toUpperCase() === fakeHitKey) {
        challenge.hits += 1;
      }
      if (challenge.hits >= this.requiredHits) {
        this.succeed(challenge);
        break;
      }
    }
    const isDone = values.noneLeft === true && taken.length === fresh.length;
    if (challenge.outcome === 'running' && isDone && this.elapsed(challenge) >= this.seconds) {
      this.fail(challenge);
    }
    return this.show(challenge);
  }

  private allowance(challenge: Challenge): number {
    const unspent = this.counted(challenge) - this.countedFrom(challenge);
    // The small margin makes up for rounding, which the server's whole ticks do not have.
    return Math.max(0, Math.floor(unspent * this.maxKeystrokesPerSecond + 1e-6));
  }

  private countedFrom(challenge: Challenge): number {
    return Math.max(challenge.keysCountedUpTo, this.counted(challenge) - savedKeySeconds);
  }

  private counted(challenge: Challenge): number {
    return Math.min(this.elapsed(challenge), this.seconds);
  }

  private begin(target: string, targetId: string): Challenge {
    const challenge: Challenge = {
      id: `challenge-${this.challenges.length + 1}`,
      target,
      targetId,
      startedAt: this.now(),
      hits: 0,
      nextKey: 1,
      keysCountedUpTo: 0,
      outcome: 'running',
    };
    this.challenges.push(challenge);
    return challenge;
  }

  private endOverdue(): void {
    const { running } = this;
    if (running !== undefined && this.elapsed(running) >= this.seconds + savedKeySeconds) {
      this.fail(running);
    }
  }

  private succeed(challenge: Challenge): void {
    challenge.outcome = 'succeeded';
    if (this.options.targetChanges !== true) {
      this.onOpened(challenge.targetId);
    }
  }

  private fail(challenge: Challenge): void {
    challenge.outcome = 'failed';
    const seconds = this.options.cooldownSeconds ?? 60;
    this.cooldownEndsAt = this.now() + seconds * 1000;
    this.onFailed(challenge.targetId, seconds);
  }

  private get running(): Challenge | undefined {
    return this.challenges.find(({ outcome }) => outcome === 'running');
  }

  private get seconds(): number {
    return this.options.secondsLeft ?? 60;
  }

  private get requiredHits(): number {
    return this.options.requiredHits ?? 10;
  }

  private get maxKeystrokesPerSecond(): number {
    return this.options.maxKeystrokesPerSecond ?? 5;
  }

  private get plugs(): ReadonlyMap<string, string> {
    return new Map(
      Object.entries(this.options.plugs ?? {}).map(([code, plug]) => [normalized(code), plug]),
    );
  }

  private elapsed(challenge: Challenge): number {
    return (this.now() - challenge.startedAt) / 1000;
  }

  private secondsUntil(moment: number): number {
    return Math.max(0, Math.ceil((moment - this.now()) / 1000));
  }

  private show(challenge: Challenge, status = 200): Response {
    if (challenge.outcome === 'succeeded' && this.options.targetChanges === true) {
      return errorResponse(409, 'errors.challengeTargetChanged');
    }
    const href = hrefOf(challenge);
    return sirenResponse(
      {
        class: ['hacking-challenge'],
        properties: this.properties(challenge),
        links: [
          { rel: ['self'], href },
          { rel: ['collection'], href: hackingChallengesPath },
        ],
        ...(challenge.outcome === 'running'
          ? { actions: [sendKeysAction(challenge), giveUpAction(challenge)] }
          : {}),
      },
      status,
    );
  }

  private properties(challenge: Challenge) {
    const wait = challenge.outcome === 'failed' ? this.secondsUntil(this.cooldownEndsAt) : 0;
    const left = Math.max(0, Math.ceil(this.seconds - this.elapsed(challenge)));
    return {
      challengeId: challenge.id,
      target: challenge.target,
      targetId: challenge.targetId,
      secondsLeft: challenge.outcome === 'running' ? left : 0,
      requiredHits: this.requiredHits,
      hits: challenge.hits,
      nextKey: challenge.nextKey,
      maxKeystrokesPerSecond: this.maxKeystrokesPerSecond,
      outcome: challenge.outcome,
      ...(wait === 0 ? {} : { cooldownSeconds: wait }),
    };
  }

  private collection() {
    const { running } = this;
    return {
      class: ['hacking-challenges'],
      properties: {},
      ...(running === undefined
        ? {}
        : {
            entities: [
              {
                rel: ['item'],
                class: ['hacking-challenge'],
                href: hrefOf(running),
                properties: this.properties(running),
              },
            ],
          }),
      links: [{ rel: ['self'], href: hackingChallengesPath }],
      actions: [
        postAction('start-hacking-challenge', hackingChallengesPath, 'Start hacking', [
          { name: 'requestId', type: 'hidden' },
          { name: 'target', type: 'hidden' },
          { name: 'targetId', type: 'hidden' },
          { name: 'plugCode', type: 'text' },
        ]),
        postAction('close-start', `${hackingChallengesPath}/closed-requests`, 'Cancel', [
          { name: 'requestId', type: 'hidden' },
        ]),
      ],
    };
  }
}

function refusal({
  status,
  code,
  retryAfterSeconds,
}: Extract<Interruption, { status: number }>): Response {
  const response = errorResponse(status, code);
  if (retryAfterSeconds !== undefined) {
    response.headers.set('Retry-After', String(retryAfterSeconds));
  }
  return response;
}

function normalized(code: unknown): string {
  return typeof code === 'string' ? code.replace(/[\s-]/g, '').toUpperCase() : '';
}

function hrefOf({ id }: Challenge): string {
  return `${hackingChallengesPath}/${id}`;
}

function sendKeysAction(challenge: Challenge) {
  return postAction('send-keys', `${hrefOf(challenge)}/keys`, 'Send keys', [
    { name: 'firstKey', type: 'number' },
    { name: 'keys', type: 'text' },
    { name: 'noneLeft', type: 'checkbox' },
  ]);
}

function giveUpAction(challenge: Challenge) {
  return postAction('give-up', `${hrefOf(challenge)}/give-up`, 'Give up', []);
}

function postAction(
  name: string,
  href: string,
  title: string,
  fields: readonly { readonly name: string; readonly type: string }[],
) {
  return { name, title, href, method: 'POST', type: 'application/json', fields };
}
