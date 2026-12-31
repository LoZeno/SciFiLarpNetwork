import {
  computerRelation,
  hackingSessionRelation,
  remoteNetworksRelation,
} from '../../src/api/siren';
import type { EncryptedItemKind } from '../../src/encryption/encryptionRequest';
import type { Interruption } from './fakeContacts';
import { HeldAnswers } from './heldAnswers';
import { errorResponse, hackingSessionPath, sirenResponse } from './sirenResources';

export const computerPath = '/api/v1/device/computer';
export const encryptionRequestsPath = '/api/v1/device/encryption-requests';

/** Offered on the session of a character with Access Cybersecurity or Access Hacking. */
export const computerFeature = {
  relation: computerRelation,
  title: 'Computer',
  href: computerPath,
};

export type ComputerSkill = 'cybersecurity' | 'hacking' | 'remoteHacking';

export interface FakeEncryptionRequest {
  readonly id: string;
  readonly code: string;
  readonly itemKind: EncryptedItemKind;
  /** The folder or file, or `inbox` or `storage` for the whole of it; empty for a message. */
  readonly itemId: string;
  /** Left out when the owner has no inbox on the network. */
  readonly ownerInboxName?: string;
  readonly state: 'open' | 'approved' | 'used' | 'cancelled' | 'expired';
  readonly level: number | null;
  /** A helper has opened it. */
  readonly isStarted?: boolean;
  /** The rest of its time; that of a new or a newly approved request when absent. */
  readonly secondsLeft?: number;
  /** The move into an encrypted folder it is for, and that folder's level; left out when it is for no move. */
  readonly move?: FakeEncryptedMove;
}

export interface FakeEncryptedMove {
  readonly parentFolderId: string;
  readonly level: number;
}

export interface FakeEncryptionOptions {
  /** Tells the games of one signed-in character from those of another. */
  readonly characterId?: string;
  /** The skills of the signed-in character, each of which opens its section of the Computer. */
  readonly skills?: readonly ComputerSkill[];
  /** Requests of other characters, which the signed-in character may open on the Computer. */
  readonly waiting?: readonly Partial<FakeEncryptionRequest>[];
  /** The encryption level of the signed-in character. */
  readonly level?: number;
  /** The keystroke cap of the minigame. */
  readonly maxKeystrokesPerSecond?: number;
  /** How long the minigame takes at least for each level. */
  readonly encryptionSecondsPerLevel?: number;
  /** How many files' time each level takes, as for a folder; 1 when absent. */
  readonly filesToEncrypt?: number;
  /** Whether the signed-in character may approve their own requests. */
  readonly canApproveOwn?: boolean;
  /** The level a helper on another device gives to each new request at once; none does when absent. */
  readonly helperLevel?: number;
  /** Whether a helper on another device opens each new request at once, so their game is under way. */
  readonly helperStarts?: boolean;
  /** Whether each open request has run out by the first check of it. */
  readonly runsOut?: boolean;
}

/** What an approved level does to what is encrypted, as the owner's pop-over shows it. */
export interface FakeComparison {
  readonly itemVersion: number;
  readonly levelBefore: number;
  readonly levelAfter: number;
}

export const sampleRequestCode = 'K7M2QX';

type Compare = (
  itemId: string,
  level: number,
  move: FakeEncryptedMove | undefined,
) => FakeComparison | null;

/** The levels from `lowest` to the character's own, with the time of each, as the server works them out. */
export function fakeChoices(
  { level = 1, encryptionSecondsPerLevel = 30, filesToEncrypt = 1 }: FakeEncryptionOptions,
  lowest = 1,
) {
  return Array.from({ length: Math.max(0, level - lowest + 1) }, (_, index) => ({
    level: lowest + index,
    seconds: (index + 1) * encryptionSecondsPerLevel * filesToEncrypt,
  }));
}

/** The server's encryption requests, and the Computer screen that approves them (WEBFORM-22). */
export class FakeEncryption {
  private stored: readonly FakeEncryptionRequest[];
  private readonly approvals = new Map<string, FakeEncryptionRequest>();
  private readonly interruptions = new Map<string, Interruption[]>();
  private readonly held = new HeldAnswers();
  private readonly comparers: Compare[] = [];

  constructor(private readonly options: FakeEncryptionOptions = {}) {
    this.stored = (options.waiting ?? []).map((request, index) => ({
      id: `request-waiting-${index + 1}`,
      code: sampleRequestCode,
      itemKind: 'file',
      itemId: '',
      state: 'open',
      level: null,
      ...request,
    }));
  }

  get requests(): readonly FakeEncryptionRequest[] {
    return this.stored;
  }

  /** Adds a part of the server that works out what a level does to what it holds, or `null` for anything else. */
  compareWith(compare: Compare): void {
    this.comparers.push(compare);
  }

  private compare({ itemId, level, move }: FakeEncryptionRequest): FakeComparison | null {
    return (
      this.comparers
        .map((compare) => compare(itemId, level ?? 0, move))
        .find((found) => found !== null) ?? null
    );
  }

  /**
   * Interrupts the next request with this method and route after `/device`, such as `GET /computer`,
   * `POST /computer/encryption-requests`, `POST /computer/encryption-requests/:id/approval` or
   * `GET /encryption-requests/:id`.
   */
  interrupt(request: string, interruption: Interruption): this {
    this.interruptions.set(request, [...(this.interruptions.get(request) ?? []), interruption]);
    return this;
  }

  /** Carries out the next request, named as in `interrupt`, but holds its answer until the returned function is called. */
  holdAnswer(request: string): () => void {
    return this.held.hold(request);
  }

  /** A helper approves the last request on their own device. */
  approveLast(level: number, secondsLeft?: number): void {
    this.changeLast({
      state: 'approved',
      level,
      ...(secondsLeft === undefined ? {} : { secondsLeft }),
    });
  }

  /** A helper opens the last request on their own device, so their game is under way. */
  startLast(): void {
    this.changeLast({ isStarted: true });
  }

  /** Ends the last request, as its time or its owner does. */
  endLast(state: 'expired' | 'cancelled'): void {
    this.changeLast({ state });
  }

  /** The owner asks for an encryption. */
  create(itemKind: EncryptedItemKind, itemId: string, move?: FakeEncryptedMove): Response {
    const { helperLevel } = this.options;
    const number = this.stored.length + 1;
    const request: FakeEncryptionRequest = {
      id: `request-${number}`,
      code: `K7M2Q${number}`,
      itemKind,
      itemId,
      state: helperLevel === undefined ? 'open' : 'approved',
      level: helperLevel === undefined ? null : (move?.level ?? helperLevel),
      isStarted: this.options.helperStarts === true,
      ...(move === undefined ? {} : { move }),
    };
    this.stored = [...this.stored, request];
    return sirenResponse(this.ownerResource(request), 201);
  }

  /** @returns the level of the approved request, or `null` when the server would refuse it as a proof. */
  approvedLevel(id: unknown, itemId: string, parentFolderId?: string): number | null {
    const request = this.find(id);
    return request?.state === 'approved' &&
      request.itemId === itemId &&
      request.move?.parentFolderId === parentFolderId
      ? request.level
      : null;
  }

  use(id: unknown): void {
    this.change(this.find(id), { state: 'used' });
  }

  handles(path: string): boolean {
    return path.startsWith(computerPath) || path.startsWith(encryptionRequestsPath);
  }

  /** @throws a `TypeError`, as `fetch` does, when the request or its answer is lost. */
  answer(method: string, path: string, body: unknown): Response | Promise<Response> {
    const route = path.slice('/api/v1/device'.length);
    const id = /encryption-requests\/([^/]+)/.exec(route)?.[1];
    const request = `${method} ${id === undefined ? route : route.replace(id, ':id')}`;
    const interruption = this.interruptions.get(request)?.shift();
    if (typeof interruption === 'object') {
      return errorResponse(interruption.status, interruption.code);
    }
    if (interruption === 'requestLost') {
      throw new TypeError('Failed to fetch');
    }
    const answer = this.carryOut(request, id, (body ?? {}) as Readonly<Record<string, unknown>>);
    if (interruption === 'answerLost') {
      throw new TypeError('Failed to fetch');
    }
    return this.held.answer(request, answer);
  }

  private carryOut(
    request: string,
    id: string | undefined,
    values: Readonly<Record<string, unknown>>,
  ): Response {
    const found = this.find(id);
    switch (request) {
      case 'GET /computer':
        return sirenResponse(screenResource(this.options.skills ?? ['cybersecurity']));
      case 'POST /computer/encryption-requests':
        return this.open(String(values.code).trim().toUpperCase());
      case 'POST /computer/encryption-requests/:id/approval':
        return this.approve(found, String(values.requestId), Number(values.level));
      case 'GET /encryption-requests/:id':
        if (this.options.runsOut === true && found?.state === 'open') {
          this.change(found, { state: 'expired' });
        }
        return found === undefined
          ? errorResponse(404, 'errors.notFound')
          : sirenResponse(this.ownerResource(this.find(id) ?? found));
      case 'DELETE /encryption-requests/:id':
        if (found?.state === 'open' || found?.state === 'approved') {
          this.change(found, { state: 'cancelled' });
        }
        return new Response(null, { status: 204 });
      default:
        return errorResponse(404, 'errors.notFound');
    }
  }

  private open(code: string): Response {
    const request = this.stored.find((known) => known.code === code);
    if (request === undefined) {
      return errorResponse(404, 'errors.encryptionRequestNotFound');
    }
    if (request.state !== 'open') {
      return errorResponse(410, 'errors.encryptionRequestExpired');
    }
    const needed = request.move?.level;
    if (needed !== undefined && needed > this.level) {
      return errorResponse(403, 'errors.encryptionLevelTooLow', { neededLevels: [String(needed)] });
    }
    this.change(request, { isStarted: true });
    return sirenResponse({
      class: ['opened-encryption-request'],
      properties: {
        encryptionRequestId: request.id,
        gameId: `game-${request.id}-${this.options.characterId ?? 'character-1'}`,
        itemKind: request.itemKind,
        ...(request.ownerInboxName === undefined ? {} : { ownerInboxName: request.ownerInboxName }),
        isMove: needed !== undefined,
        choices: fakeChoices(this.options).filter(
          ({ level }) => needed === undefined || level === needed,
        ),
        maxKeystrokesPerSecond: this.options.maxKeystrokesPerSecond ?? 3,
      },
      links: [{ rel: [computerRelation], href: computerPath }],
      actions: [approveAction(request.id)],
    });
  }

  /** Recognises a repeated approval before it looks at the state of the request, as the server does. */
  private approve(
    request: FakeEncryptionRequest | undefined,
    requestId: string,
    level: number,
  ): Response {
    const known = this.approvals.get(requestId);
    if (known !== undefined && known.id === request?.id) {
      return approvalResponse(known);
    }
    if (request?.state !== 'open') {
      return errorResponse(410, 'errors.encryptionRequestExpired');
    }
    if (level < 1 || level > this.level) {
      return errorResponse(403, 'errors.encryptionLevelNotAllowed');
    }
    const approved: FakeEncryptionRequest = { ...request, state: 'approved', level };
    this.change(request, approved);
    this.approvals.set(requestId, approved);
    return approvalResponse(approved);
  }

  private get level(): number {
    return this.options.level ?? 1;
  }

  private find(id: unknown): FakeEncryptionRequest | undefined {
    return this.stored.find((request) => request.id === id);
  }

  private changeLast(values: Partial<FakeEncryptionRequest>): void {
    this.change(this.stored.at(-1), values);
  }

  private change(
    request: FakeEncryptionRequest | undefined,
    values: Partial<FakeEncryptionRequest>,
  ): void {
    this.stored = this.stored.map((other) => (other === request ? { ...other, ...values } : other));
  }

  private ownerResource(request: FakeEncryptionRequest) {
    const href = `${encryptionRequestsPath}/${request.id}`;
    const isOpen = request.state === 'open';
    const comparison =
      request.state === 'approved' && request.itemKind !== 'message' ? this.compare(request) : null;
    const canApprove = isOpen && this.options.canApproveOwn === true;
    return {
      class: ['encryption-request'],
      properties: {
        encryptionRequestId: request.id,
        code: request.code,
        itemKind: request.itemKind,
        state: request.state,
        secondsLeft: secondsLeftOf(request),
        ...(request.level === null ? {} : { level: request.level }),
        isStarted: request.isStarted === true || request.level !== null,
        ...(comparison === null ? {} : { comparison }),
      },
      links: [{ rel: ['self'], href }],
      actions: [
        {
          name: 'cancel-encryption-request',
          title: 'Close',
          href,
          method: 'DELETE',
          type: 'application/json',
        },
        ...(canApprove ? [openAction('Approve it myself', 'hidden')] : []),
      ],
    };
  }
}

function secondsLeftOf({ state, secondsLeft }: FakeEncryptionRequest): number {
  switch (state) {
    case 'open':
      return secondsLeft ?? 300;
    case 'approved':
      return secondsLeft ?? 1_800;
    default:
      return 0;
  }
}

function approvalResponse({ id, level }: FakeEncryptionRequest): Response {
  return sirenResponse({
    class: ['encryption-approval'],
    properties: { encryptionRequestId: id, level },
    links: [{ rel: [computerRelation], href: computerPath }],
  });
}

function approveAction(id: string) {
  return {
    name: 'approve-encryption-request',
    title: 'Approve',
    href: `${computerPath}/encryption-requests/${id}/approval`,
    method: 'POST',
    type: 'application/json',
    fields: [
      { name: 'requestId', type: 'hidden' },
      { name: 'level', type: 'number' },
    ],
  };
}

function openAction(title: string, codeType: string) {
  return {
    name: 'open-encryption-request',
    title,
    href: `${computerPath}/encryption-requests`,
    method: 'POST',
    type: 'application/json',
    fields: [{ name: 'code', type: codeType }],
  };
}

function screenResource(skills: readonly ComputerSkill[]) {
  return {
    class: ['computer-screen'],
    properties: { requestCodeLength: 6, maximumDatapadCodeLength: 32 },
    links: [
      { rel: ['self'], href: computerPath },
      ...(skills.includes('remoteHacking')
        ? [
            { rel: [remoteNetworksRelation], href: `${computerPath}/remote-networks` },
            { rel: [hackingSessionRelation], href: hackingSessionPath },
          ]
        : []),
    ],
    actions: [
      ...(skills.includes('cybersecurity')
        ? [openAction('Open request', 'text'), openDatapadToEncryptAction]
        : []),
      ...(skills.includes('hacking') ? [openDatapadAction] : []),
    ],
  };
}

const openDatapadAction = {
  name: 'open-datapad',
  title: 'Hack a datapad',
  href: `${computerPath}/datapad-openings`,
  method: 'POST',
  type: 'application/json',
  fields: [{ name: 'accessCode', type: 'text' }],
};

const openDatapadToEncryptAction = {
  ...openDatapadAction,
  name: 'open-datapad-to-encrypt',
  title: 'Encrypt a datapad',
  href: `${computerPath}/datapads-to-encrypt`,
};
