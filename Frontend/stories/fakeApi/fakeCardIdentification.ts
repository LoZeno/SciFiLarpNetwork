import type { Interruption } from './fakeContacts';
import { errorResponse, sirenResponse } from './sirenResources';
import { FakeWaitedRuns, type FakeWaitedRun } from './fakeWaitedRuns';

export interface FakeCard {
  /** The QR code of the one card. */
  readonly qrCode: string;
  /** The code printed on it, for typing. */
  readonly printedCode: string;
}

/** What the server tells once the wait is over: the card, as a Siren entity, or why the character cannot read it. */
export type FakeCardAnswer =
  { readonly card: object } | { readonly status: number; readonly code: string };

/** One kind of card as the server identifies it. */
export interface FakeCardKind<Card extends FakeCard> {
  /** The address of the screen. */
  readonly path: string;
  readonly resource: object;
  /** Answers a code of a stored card. */
  readonly identify: (card: Card) => FakeCardAnswer;
  /** The QR code of a card of another kind, and the error it gets. */
  readonly otherCard: { readonly qrCode: string; readonly error: string };
}

export interface FakeCardsOptions<Card> {
  readonly stored?: readonly Card[];
  /** The wait time in force; without one the answer comes at once. */
  readonly waitSeconds?: number;
}

/** The server's cards of one kind as a player identifies them. */
export class FakeCardIdentification<Card extends FakeCard> {
  private readonly interruptions = new Map<string, Interruption[]>();
  private readonly runs: FakeWaitedRuns<FakeCardAnswer>;

  constructor(
    private readonly kind: FakeCardKind<Card>,
    private readonly options: FakeCardsOptions<Card> = {},
  ) {
    this.runs = new FakeWaitedRuns('identification', options.waitSeconds ?? 0);
  }

  /** Interrupts the next request with this method and route: `GET`, `POST /identifications` or
   * `GET /identifications/:id`. */
  interrupt(request: string, interruption: Interruption): this {
    this.interruptions.set(request, [...(this.interruptions.get(request) ?? []), interruption]);
    return this;
  }

  /** Stops the running identification, as a start on another device does. */
  stop(): void {
    this.runs.stop();
  }

  /** @throws a `TypeError`, as `fetch` does, when the request or its answer is lost. */
  answer(method: string, path: string, body: unknown): Response {
    const route = path.slice(this.kind.path.length);
    const id = /^\/identifications\/(.+)$/.exec(route)?.[1];
    const request = `${method} ${id === undefined ? route : '/identifications/:id'}`.trim();
    const interruption = this.interruptions.get(request)?.shift();
    if (typeof interruption === 'object') {
      return errorResponse(interruption.status, interruption.code);
    }
    if (interruption === 'requestLost') {
      throw new TypeError('Failed to fetch');
    }
    const answer = this.carryOut(request, id, body);
    if (interruption === 'answerLost') {
      throw new TypeError('Failed to fetch');
    }
    return answer;
  }

  private carryOut(request: string, id: string | undefined, body: unknown): Response {
    switch (request) {
      case 'GET':
        return sirenResponse(this.kind.resource);
      case 'POST /identifications':
        return this.start(body as { readonly requestId: string; readonly code: string });
      case 'GET /identifications/:id': {
        const run = this.runs.find(id);
        return run === null ? stopped() : this.tell(run, 200);
      }
      case 'DELETE /identifications/:id':
        if (this.runs.find(id) !== null) {
          this.stop();
        }
        return new Response(null, { status: 204 });
      default:
        return errorResponse(404, 'errors.notFound');
    }
  }

  private start(sent: { readonly requestId: string; readonly code: string }): Response {
    const code = sent.code.trim().toLowerCase();
    const card = this.options.stored?.find(
      ({ qrCode, printedCode }) => qrCode === code || bare(printedCode) === bare(code),
    );
    if (card === undefined) {
      return code === this.kind.otherCard.qrCode
        ? errorResponse(409, this.kind.otherCard.error)
        : errorResponse(404, 'errors.codeNotRecognized');
    }
    const run = this.runs.start(sent.requestId, this.kind.identify(card));
    return run.isStopped ? stopped() : this.tell(run, 201);
  }

  private tell(run: FakeWaitedRun<FakeCardAnswer>, status: number): Response {
    const { id, startedAtUtc, result } = run;
    const secondsLeft = this.runs.secondsLeft(run);
    const isComplete = secondsLeft === 0;
    if (isComplete && 'code' in result) {
      return errorResponse(result.status, result.code);
    }
    const href = `${this.kind.path}/identifications/${id}`;
    return sirenResponse(
      {
        class: ['card-identification'],
        properties: { identificationId: id, startedAtUtc, secondsLeft },
        entities: isComplete && 'card' in result ? [result.card] : [],
        links: [{ rel: ['self'], href }],
        actions: isComplete
          ? []
          : [
              {
                name: 'stop-identification',
                title: 'Stop',
                href,
                method: 'DELETE',
                type: 'application/json',
              },
            ],
      },
      status,
    );
  }
}

function stopped(): Response {
  return errorResponse(410, 'errors.identificationStopped');
}

/** The code as the server compares it: without case, spaces and hyphens. */
function bare(code: string): string {
  return code.toLowerCase().replace(/[\s-]/g, '');
}

export function identificationResource(
  path: string,
  resourceClass: string,
  action: { readonly name: string; readonly title: string },
) {
  return {
    class: [resourceClass],
    properties: {},
    links: [{ rel: ['self'], href: path }],
    actions: [
      {
        ...action,
        href: `${path}/identifications`,
        method: 'POST',
        type: 'application/json',
        fields: [
          { name: 'requestId', type: 'hidden' },
          { name: 'code', type: 'text' },
        ],
      },
    ],
  };
}
