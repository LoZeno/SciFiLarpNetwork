import {
  biochemistryLabRelation,
  characterProductsRelation,
  medicalChemistryLabRelation,
  technicalWorkbenchRelation,
} from '../../src/api/siren';
import { characterProductsPath } from './fakeCharacterProducts';
import type { Interruption } from './fakeContacts';
import { itemFacts, itemImageLinks, sampleItem, type FakeItem } from './fakeItems';
import {
  sampleSubstance,
  sampleToxin,
  substanceFacts,
  substanceImageLinks,
  type FakeSubstance,
} from './fakeSubstances';
import { errorResponse, sirenResponse } from './sirenResources';

/** Offered on the session of a character with access to the biochemistry lab. */
export const biochemistryLabFeature = {
  relation: biochemistryLabRelation,
  title: 'Biochemistry lab',
  href: '/api/v1/device/workbenches/biochemistry-lab',
};

/** Offered on the session of a character with access to the medical chemistry lab. */
export const medicalChemistryLabFeature = {
  relation: medicalChemistryLabRelation,
  title: 'Medical chemistry lab',
  href: '/api/v1/device/workbenches/medical-chemistry-lab',
};

/** Offered on the session of a character with access to the technical workbench. */
export const technicalWorkbenchFeature = {
  relation: technicalWorkbenchRelation,
  title: 'Technical workbench',
  href: '/api/v1/device/workbenches/technical-workbench',
};

export type WorkbenchFeature = typeof biochemistryLabFeature;

export interface FakeInputCard {
  readonly cardId: string;
  /** What the player scans or types. */
  readonly code: string;
  readonly name: string;
  /** Why the workbench does not take the card; none when absent. */
  readonly refusal?: 'errors.cardUsedUp' | 'errors.wrongCardKind';
}

export const nightRoot1: FakeInputCard = { cardId: 'card-1', code: 'ROOT-1', name: 'Night root' };
export const nightRoot2: FakeInputCard = { cardId: 'card-2', code: 'ROOT-2', name: 'Night root' };
export const blackSalt: FakeInputCard = { cardId: 'card-3', code: 'SALT-1', name: 'Black salt' };
export const usedUpCard: FakeInputCard = {
  cardId: 'card-4',
  code: 'USED-1',
  name: 'Black salt',
  refusal: 'errors.cardUsedUp',
};
export const wrongCard: FakeInputCard = {
  cardId: 'card-5',
  code: 'WRONG-1',
  name: 'Medkit',
  refusal: 'errors.wrongCardKind',
};

export const sampleInputs = [nightRoot1, nightRoot2, blackSalt, usedUpCard, wrongCard] as const;

export const copperWire1: FakeInputCard = {
  cardId: 'card-6',
  code: 'WIRE-1',
  name: 'Copper wire',
};
export const copperWire2: FakeInputCard = {
  cardId: 'card-7',
  code: 'WIRE-2',
  name: 'Copper wire',
};
export const powerCell: FakeInputCard = { cardId: 'card-8', code: 'CELL-1', name: 'Power cell' };

/** The item cards that the technical workbench takes. */
export const sampleComponents = [copperWire1, copperWire2, powerCell] as const;

export const samplePickupCode = 'K7QM2X';

export interface FakeWorkbenchOptions {
  readonly cards?: readonly FakeInputCard[];
  /** What every mix comes to; it makes `product` when absent. */
  readonly comesTo?: 'made' | 'beyondSkill' | 'nothing';
  readonly product?: FakeSubstance | FakeItem;
  readonly failureUsesUpCards?: boolean;
  readonly maximumCards?: number;
  /** The wait time in force. */
  readonly waitSeconds?: number;
  /** How far the server's clock is ahead of this device's, in milliseconds. */
  readonly clockAheadMs?: number;
}

type Outcome = 'made' | 'beyondSkill' | 'nothingMade' | 'nothingMadeUsedUp';

interface FakeAttempt {
  readonly id: string;
  readonly requestId: string;
  readonly cardIds: readonly string[];
  readonly startedAtUtc: string;
  readonly endsAtMs: number;
  readonly outcome: Outcome | null;
  readonly isStopped: boolean;
}

/** One workbench of the server as one character uses it. */
export class FakeWorkbench {
  private readonly interruptions = new Map<string, Interruption[]>();
  private readonly usedUp = new Set<string>();
  private readonly closed = new Set<string>();
  private current: FakeAttempt | null = null;
  private count = 0;
  private failureUsesUpCards: boolean;

  constructor(
    private readonly options: FakeWorkbenchOptions = {},
    private readonly feature: WorkbenchFeature = biochemistryLabFeature,
  ) {
    this.failureUsesUpCards = options.failureUsesUpCards ?? false;
  }

  /** The address of the workbench, where every address of its requests begins. */
  get path(): string {
    return this.feature.href;
  }

  /** Makes failures use up the cards from now on, as a game master does in Game settings. */
  turnOnFailureUsesUpCards(): void {
    this.failureUsesUpCards = true;
  }

  /** Interrupts the next request with this method and route, such as `GET` or `POST /attempts/:id/result`. */
  interrupt(request: string, interruption: Interruption): this {
    this.interruptions.set(request, [...(this.interruptions.get(request) ?? []), interruption]);
    return this;
  }

  /** Stops the running attempt, as a start on another device does. */
  stop(): void {
    if (this.current !== null) {
      this.current = { ...this.current, isStopped: true };
    }
  }

  /** Uses up a card, as another character's attempt does. */
  useUpElsewhere({ cardId }: FakeInputCard): void {
    this.usedUp.add(cardId);
  }

  /** @throws a `TypeError`, as `fetch` does, when the request or its answer is lost. */
  answer(method: string, path: string, body: unknown): Response {
    const route = path.slice(this.path.length).replace(/^(\/attempts\/)[^/]+/, '$1:id');
    const request = `${method} ${route}`.trim();
    const interruption = this.interruptions.get(request)?.shift();
    if (typeof interruption === 'object') {
      return errorResponse(interruption.status, interruption.code, interruption.errors);
    }
    if (interruption === 'requestLost') {
      throw new TypeError('Failed to fetch');
    }
    const answer = this.carryOut(request, path.split('/').at(route.endsWith('/result') ? -2 : -1), {
      ...(body as Record<string, unknown> | null),
    });
    if (interruption === 'answerLost') {
      throw new TypeError('Failed to fetch');
    }
    return answer;
  }

  private carryOut(
    request: string,
    id: string | undefined,
    values: Readonly<Record<string, unknown>>,
  ): Response {
    switch (request) {
      case 'GET':
        return sirenResponse(this.screen());
      case 'POST /cards':
        return this.readCard(String(values.code), values.benchCardIds as readonly string[]);
      case 'POST /attempts':
        return this.start(
          String(values.requestId),
          values.cardIds as readonly string[],
          values.sawFailureWarning === true,
        );
      case 'POST /attempts/:id/result':
        return this.finish(id);
      case 'DELETE /attempts/:id':
        if (this.current !== null && this.current.id === id && this.current.outcome === null) {
          this.stop();
        }
        return new Response(null, { status: 204 });
      case 'POST /closed-requests':
        return this.closeStart(String(values.requestId));
      default:
        return errorResponse(404, 'errors.notFound');
    }
  }

  private readCard(code: string, benchCardIds: readonly string[]): Response {
    const { cards = this.sampleCards() } = this.options;
    const card = cards.find((known) => known.code === code.trim().toUpperCase());
    if (card === undefined) {
      return errorResponse(404, 'errors.codeNotRecognized');
    }
    if (card.refusal !== undefined) {
      return errorResponse(409, card.refusal);
    }
    if (this.usedUp.has(card.cardId)) {
      return errorResponse(409, 'errors.cardUsedUp');
    }
    return benchCardIds.includes(card.cardId)
      ? errorResponse(409, 'errors.cardAlreadyOnBench')
      : sirenResponse({
          class: ['workbench-card'],
          properties: { cardId: card.cardId, name: card.name },
          links: [this.screenLink()],
        });
  }

  private start(
    requestId: string,
    cardIds: readonly string[],
    sawFailureWarning: boolean,
  ): Response {
    if (this.closed.has(requestId)) {
      return errorResponse(409, 'errors.requestCancelled');
    }
    if (this.current?.requestId === requestId) {
      return this.current.isStopped
        ? errorResponse(410, 'errors.workbenchAttemptStopped')
        : sirenResponse(this.resource({ ...this.current, outcome: null }), 201);
    }
    const conflict = this.usedUpConflict(cardIds);
    if (conflict !== null) {
      return conflict;
    }
    if (this.failureUsesUpCards && !sawFailureWarning) {
      return errorResponse(409, 'errors.failureNowUsesUpCards');
    }
    const { waitSeconds = 45, clockAheadMs = 0 } = this.options;
    this.count += 1;
    this.current = {
      id: `attempt-${this.count}`,
      requestId,
      cardIds,
      startedAtUtc: new Date(Date.now() + clockAheadMs).toISOString(),
      endsAtMs: performance.now() + waitSeconds * 1000,
      outcome: null,
      isStopped: false,
    };
    return sirenResponse(this.resource(this.current), 201);
  }

  private finish(id: string | undefined): Response {
    const attempt = this.current;
    if (attempt === null || attempt.id !== id || attempt.isStopped) {
      return errorResponse(410, 'errors.workbenchAttemptStopped');
    }
    if (attempt.outcome !== null || secondsLeft(attempt) > 0) {
      return sirenResponse(this.resource(attempt));
    }
    const conflict = this.usedUpConflict(attempt.cardIds);
    if (conflict !== null) {
      return conflict;
    }
    const outcome = this.outcome();
    if (outcome === 'made' || outcome === 'nothingMadeUsedUp') {
      attempt.cardIds.forEach((cardId) => this.usedUp.add(cardId));
    }
    this.current = { ...attempt, outcome };
    return sirenResponse(this.resource(this.current));
  }

  private outcome(): Outcome {
    const { comesTo = 'made' } = this.options;
    if (comesTo !== 'nothing') {
      return comesTo;
    }
    return this.failureUsesUpCards ? 'nothingMadeUsedUp' : 'nothingMade';
  }

  private closeStart(requestId: string): Response {
    this.closed.add(requestId);
    const started = this.current?.requestId === requestId ? this.current : null;
    return sirenResponse({
      class: ['closed-workbench-start'],
      properties: { hadStarted: started !== null, attemptId: started?.id },
      actions: started === null ? [] : [this.cancelAction(started)],
    });
  }

  private usedUpConflict(cardIds: readonly string[]): Response | null {
    const usedUp = cardIds.filter((cardId) => this.usedUp.has(cardId));
    return usedUp.length === 0
      ? null
      : errorResponse(409, 'errors.benchCardUsedUp', { cardIds: usedUp });
  }

  private resource(attempt: FakeAttempt) {
    const { id, startedAtUtc, outcome } = attempt;
    const { product = this.sampleProduct() } = this.options;
    const isMade = outcome === 'made';
    return {
      class: ['workbench-attempt'],
      properties: {
        attemptId: id,
        startedAtUtc,
        secondsLeft: secondsLeft(attempt),
        ...(outcome === null ? {} : { outcome }),
        ...(isMade ? { pickupCode: samplePickupCode } : {}),
      },
      ...(isMade
        ? {
            entities: [madeEntity(product)],
          }
        : {}),
      links: [this.screenLink()],
      actions:
        outcome === null
          ? [
              this.jsonAction('get-result', `/attempts/${id}/result`, 'POST', 'Make'),
              this.cancelAction(attempt),
            ]
          : [],
    };
  }

  private screen() {
    const { failureUsesUpCards } = this;
    const { maximumCards = 100 } = this.options;
    return {
      class: ['workbench-screen'],
      properties: { title: this.feature.title, failureUsesUpCards, maximumCards },
      links: [
        { rel: ['self'], href: this.path },
        { rel: [characterProductsRelation], href: characterProductsPath, title: 'My products' },
      ],
      actions: [
        this.jsonAction('read-card', '/cards', 'POST', 'Add card'),
        this.jsonAction('start-attempt', '/attempts', 'POST', 'Make'),
        this.jsonAction('close-start', '/closed-requests', 'POST', 'Stop'),
      ],
    };
  }

  private sampleCards(): readonly FakeInputCard[] {
    return this.feature === technicalWorkbenchFeature ? sampleComponents : sampleInputs;
  }

  private sampleProduct(): FakeSubstance | FakeItem {
    if (this.feature === technicalWorkbenchFeature) {
      return sampleItem();
    }
    return this.feature === medicalChemistryLabFeature ? sampleSubstance() : sampleToxin();
  }

  private screenLink() {
    return { rel: [this.feature.relation], href: this.path };
  }

  private cancelAction({ id }: FakeAttempt) {
    return this.jsonAction('cancel-attempt', `/attempts/${id}`, 'DELETE', 'Stop');
  }

  private jsonAction(name: string, route: string, method: string, title: string) {
    return { name, title, href: `${this.path}${route}`, method, type: 'application/json' };
  }
}

function madeEntity(product: FakeSubstance | FakeItem) {
  return 'role' in product
    ? {
        rel: ['urn:scifilarnetwork:rels:made-substance'],
        class: ['identified-substance'],
        properties: substanceFacts(product),
        links: substanceImageLinks(product),
      }
    : {
        rel: ['urn:scifilarnetwork:rels:made-item'],
        class: ['identified-item'],
        properties: itemFacts(product),
        links: itemImageLinks(product),
      };
}

function secondsLeft({ endsAtMs }: FakeAttempt): number {
  return Math.max(0, Math.ceil((endsAtMs - performance.now()) / 1000));
}
