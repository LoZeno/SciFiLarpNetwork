import type { Interruption } from './fakeContacts';
import { errorResponse, sirenResponse } from './sirenResources';

export interface FakeCard {
  /** The QR code of the one card. */
  readonly qrCode: string;
  /** The code printed on it, for typing. */
  readonly printedCode: string;
}

/** One kind of card as the server identifies it. */
export interface FakeCardKind<Card extends FakeCard> {
  /** The address of the screen. */
  readonly path: string;
  readonly resource: object;
  /** Answers a code of a stored card. */
  readonly identify: (card: Card) => Response;
  /** The QR code of a card of another kind, and the error it gets. */
  readonly otherCard: { readonly qrCode: string; readonly error: string };
}

/** The server's cards of one kind as a player identifies them. */
export class FakeCardIdentification<Card extends FakeCard> {
  private readonly interruptions = new Map<string, Interruption[]>();

  constructor(
    private readonly kind: FakeCardKind<Card>,
    private readonly stored: readonly Card[] = [],
  ) {}

  /** Interrupts the next request with this method and route: `GET` or `POST /identifications`. */
  interrupt(request: string, interruption: Interruption): this {
    this.interruptions.set(request, [...(this.interruptions.get(request) ?? []), interruption]);
    return this;
  }

  /** @throws a `TypeError`, as `fetch` does, when the request or its answer is lost. */
  answer(method: string, path: string, body: unknown): Response {
    const request = `${method} ${path.slice(this.kind.path.length)}`.trim();
    const interruption = this.interruptions.get(request)?.shift();
    if (typeof interruption === 'object') {
      return errorResponse(interruption.status, interruption.code);
    }
    if (interruption !== undefined) {
      throw new TypeError('Failed to fetch');
    }
    if (request === 'GET') {
      return sirenResponse(this.kind.resource);
    }
    return request === 'POST /identifications'
      ? this.identify((body as { readonly code?: unknown }).code)
      : errorResponse(404, 'errors.notFound');
  }

  private identify(entered: unknown): Response {
    const code = String(entered).trim().toLowerCase();
    const card = this.stored.find(
      ({ qrCode, printedCode }) => qrCode === code || bare(printedCode) === bare(code),
    );
    if (card !== undefined) {
      return this.kind.identify(card);
    }
    return code === this.kind.otherCard.qrCode
      ? errorResponse(409, this.kind.otherCard.error)
      : errorResponse(404, 'errors.codeNotRecognized');
  }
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
        fields: [{ name: 'code', type: 'text' }],
      },
    ],
  };
}
