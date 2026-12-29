import {
  breachRelation,
  deviceRelation,
  hackingChallengesRelation,
  hackingSessionRelation,
} from '../../src/api/siren';
import type { Interruption } from './fakeContacts';
import { hackingChallengesPath } from './fakeHackingChallenges';
import {
  breachPath,
  devicePath,
  errorResponse,
  hackingSessionPath,
  networksPath,
  sirenResponse,
} from './sirenResources';

const accessPattern = new RegExp(`^${networksPath}/([^/]+)/hacking-access$`);

export interface FakeBreachesOptions {
  /** What every network needs to open; at 0 it opens with no challenge. */
  readonly level?: number;
  /** The game shows levels to hackers. */
  readonly showsLevels?: boolean;
  /** The session this device already has, such as after a browser reload. */
  readonly session?: { readonly networkId: string; readonly isBreached?: boolean };
  /** The datapads that take copies, by the code that chooses them, or the refusal of that code. */
  readonly datapads?: Readonly<Record<string, string>>;
  /** The datapad chosen before the page was loaded. */
  readonly datapadName?: string;
}

interface Session {
  readonly sessionId: string;
  readonly networkId: string;
  isBreached: boolean;
  datapadName: string | null;
}

/** The hacking access of the device's networks, and the breach it opens (SPEC-68). A network's code is its id here. */
export class FakeBreaches {
  private session: Session | null = null;
  private sessionCount = 0;
  private contacts = 0;
  private readonly interruptions = new Map<string, Interruption[]>();

  constructor(private readonly options: FakeBreachesOptions = {}) {
    if (options.session !== undefined) {
      this.start(options.session.networkId, options.session.isBreached ?? false);
      this.session!.datapadName = options.datapadName ?? null;
    }
  }

  /** Interrupts the next request with this method and address after the device's, such as `POST /breach/datapad`. */
  interrupt(request: string, interruption: Interruption): this {
    this.interruptions.set(request, [...(this.interruptions.get(request) ?? []), interruption]);
    return this;
  }

  handles(path: string): boolean {
    return path === hackingSessionPath || path.startsWith(breachPath) || accessPattern.test(path);
  }

  get isOpen(): boolean {
    return this.session !== null;
  }

  /** How often the page has read its session. */
  get contactCount(): number {
    return this.contacts;
  }

  /** A challenge on the network was won. */
  breach(networkId: string): void {
    if (this.session?.networkId === networkId) {
      this.session.isBreached = true;
    }
  }

  /** The session ends without the page, or another screen of the device ended it. */
  end(): void {
    this.session = null;
  }

  /** Lets another hacker in on this device, as another tab does. */
  start(networkId: string, isBreached = false): void {
    this.sessionCount += 1;
    this.session = {
      sessionId: `hacking-session-${this.sessionCount}`,
      networkId,
      isBreached: isBreached || this.level === 0,
      datapadName: null,
    };
  }

  /** @throws a `TypeError`, as `fetch` does, when the request or its answer is lost. */
  answer(method: string, path: string, body: unknown): Response {
    const networkId = accessPattern.exec(path)?.[1];
    const request = `${method} ${networkId === undefined ? path.slice(devicePath.length) : '/hacking-access'}`;
    const interruption = this.interruptions.get(request)?.shift();
    if (typeof interruption === 'object') {
      return errorResponse(interruption.status, interruption.code);
    }
    if (interruption === 'requestLost') {
      throw new TypeError('Failed to fetch');
    }
    const answer = this.carryOut(request, networkId, body);
    if (interruption === 'answerLost') {
      throw new TypeError('Failed to fetch');
    }
    return answer;
  }

  private carryOut(request: string, networkId: string | undefined, body: unknown): Response {
    if (request === 'POST /hacking-access') {
      this.start(networkId ?? '');
      return sirenResponse(this.sessionEntity(this.session!), 201);
    }
    if (request === 'DELETE /hacking-session') {
      this.end();
      return new Response(null, { status: 204 });
    }
    const { session } = this;
    if (session === null) {
      return errorResponse(401, 'errors.breachEnded');
    }
    if (request === 'GET /hacking-session') {
      this.contacts += 1;
      return sirenResponse(this.sessionEntity(session));
    }
    if (!session.isBreached) {
      return errorResponse(403, 'errors.networkNotBreached');
    }
    switch (request) {
      case 'GET /breach':
        return sirenResponse(breachEntity(session));
      case 'POST /breach/datapad':
        return this.chooseDatapad(session, (body as { readonly accessCode: string }).accessCode);
      default:
        return errorResponse(404, 'errors.notFound');
    }
  }

  private chooseDatapad(session: Session, code: string): Response {
    const datapad = this.options.datapads?.[code] ?? 'errors.codeNotRecognized';
    if (datapad.startsWith('errors.')) {
      return errorResponse(409, datapad);
    }
    session.datapadName = datapad;
    return sirenResponse(breachEntity(session));
  }

  private get level(): number {
    return this.options.level ?? 1;
  }

  private sessionEntity({ sessionId, networkId, isBreached }: Session) {
    return {
      class: ['hacking-session'],
      properties: {
        sessionId,
        networkId,
        networkCode: networkId,
        isBreached,
        expiresAtUtc: '2027-05-02T04:00:00Z',
        ...(this.options.showsLevels === true ? { protectionLevel: this.level } : {}),
      },
      links: [
        { rel: ['self'], href: hackingSessionPath },
        { rel: [deviceRelation], href: devicePath },
        { rel: [hackingChallengesRelation], href: hackingChallengesPath },
        ...(isBreached ? [{ rel: [breachRelation], href: breachPath }] : []),
      ],
      actions: [leaveAction],
    };
  }
}

const leaveAction = {
  name: 'leave',
  href: hackingSessionPath,
  method: 'DELETE',
  type: 'application/json',
  title: 'Leave',
};

function breachEntity({ networkId, datapadName }: Session) {
  return {
    class: ['breach'],
    properties: {
      networkId,
      networkCode: networkId,
      ...(datapadName === null ? {} : { datapadName }),
    },
    links: [
      { rel: ['self'], href: breachPath },
      { rel: [hackingSessionRelation], href: hackingSessionPath },
    ],
    actions: [
      {
        name: 'choose-datapad',
        href: `${breachPath}/datapad`,
        method: 'POST',
        type: 'application/json',
        title: 'Choose datapad',
        fields: [{ name: 'accessCode', type: 'text' }],
      },
      leaveAction,
    ],
  };
}
