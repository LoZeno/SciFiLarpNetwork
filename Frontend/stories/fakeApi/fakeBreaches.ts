import {
  backgroundImageRelation,
  breachNewsRelation,
  breachFilesRelation,
  breachNodesRelation,
  breachRelation,
  deviceRelation,
  hackingChallengesRelation,
  hackingSessionRelation,
} from '../../src/api/siren';
import { FakeBreachFiles, type FakeBreachTree } from './fakeBreachFiles';
import { FakeBreachMessages, type FakeBreachMessage } from './fakeBreachMessages';
import {
  breachNewsPath,
  FakeBreachNews,
  type FakeBreachStory,
  type FakePlanting,
} from './fakeBreachNews';
import type { Interruption } from './fakeContacts';
import { hackingChallengesPath } from './fakeHackingChallenges';
import type { BreachNodeKind } from '../../src/breaches/breachNode';
import {
  breachPath,
  devicePath,
  errorResponse,
  hackingSessionPath,
  networksPath,
  sirenResponse,
} from './sirenResources';

export const remoteNetworksPath = `${devicePath}/computer/remote-networks`;
export const remoteBreachPath = `${devicePath}/remote-breach`;

const nodesPath = `${breachPath}/nodes`;
const nodePageSize = 20;

const accessPattern = new RegExp(`^${networksPath}/([^/]+)/hacking-access$`);

export interface FakeBreachNode extends FakeBreachTree {
  readonly nodeId: string;
  readonly kind: BreachNodeKind;
  readonly label: string;
  /** What it needs to open; 0 when absent. */
  readonly level?: number;
  /** The hacker has opened it before the page was loaded. */
  readonly isOpen?: boolean;
  /** The messages of an inbox, newest first. A story or test may change the list while the page is shown. */
  readonly messages?: readonly FakeBreachMessage[];
  /** The wait it is already in when the page is loaded. */
  readonly cooldownSeconds?: number;
}

/** A network that the signed-in one bridges to (SPEC-50). */
export interface FakeRemoteNetwork {
  readonly networkId: string;
  readonly name: string;
  readonly theme?: string;
  readonly level?: number;
  /** The address of its uploaded background image; absent when it uses the image of its theme. */
  readonly backgroundImageHref?: string;
}

export interface FakeBreachesOptions {
  /** What every network needs to open; at 0 it opens with no challenge. */
  readonly level?: number;
  /** The game shows levels to hackers. */
  readonly showsLevels?: boolean;
  /** The session this device already has, such as after a browser reload. */
  readonly session?: { readonly networkId: string; readonly isBreached?: boolean };
  /** The networks that a signed-in character reaches through a bridge, by name. */
  readonly remoteNetworks?: readonly FakeRemoteNetwork[];
  /** The one of them that is breached before the page is loaded. */
  readonly remoteSession?: string;
  /** The datapads that take copies, by the code that chooses them, or the refusal of that code. */
  readonly datapads?: Readonly<Record<string, string>>;
  /** The datapad chosen before the page was loaded. */
  readonly datapadName?: string;
  /** The inboxes and Storages of every network, in the order of the list. */
  readonly nodes?: readonly FakeBreachNode[];
  /** The active stories of every network, newest start first. */
  readonly news?: readonly FakeBreachStory[];
  /** Planting a story in the news; absent when the hacker's level is too low. */
  readonly planting?: FakePlanting;
}

interface CopyBody {
  readonly requestId: string;
  readonly sourceId: string;
  readonly attachmentId?: string;
}

interface Session {
  readonly sessionId: string;
  readonly networkId: string;
  /** The breached network, when a bridge leads to it. */
  readonly remote: FakeRemoteNetwork | null;
  isBreached: boolean;
  datapadName: string | null;
}

/** The hacking access of the device's networks, and the breach it opens (SPEC-68). A network's code is its id here. */
export class FakeBreaches {
  readonly news: FakeBreachNews;
  private session: Session | null = null;
  private readonly bridgesRemoved = new Set<string>();
  private sessionCount = 0;
  private contacts = 0;
  private readonly interruptions = new Map<string, Interruption[]>();
  private readonly openNodes = new Set<string>();
  private readonly cooldowns = new Map<string, number>();
  private readonly storages = new Map<string, FakeBreachFiles>();
  private readonly inboxes = new Map<string, FakeBreachMessages>();
  /** The name of the datapad each request id copied to. */
  private readonly copies = new Map<string, string>();

  constructor(
    private readonly options: FakeBreachesOptions = {},
    private readonly now: () => number = () => performance.now(),
  ) {
    this.news = new FakeBreachNews(
      options.news ?? [],
      options.showsLevels === true,
      now,
      options.planting,
    );
    for (const node of options.nodes ?? []) {
      const { nodeId, isOpen, cooldownSeconds } = node;
      if (node.kind === 'storage') {
        this.storages.set(
          nodeId,
          new FakeBreachFiles(
            `${nodeHref(node)}/files`,
            node.level ?? 0,
            node,
            options.showsLevels === true,
          ),
        );
      } else {
        this.inboxes.set(
          nodeId,
          new FakeBreachMessages(
            nodeHref(node),
            node.level ?? 0,
            node.messages ?? [],
            options.showsLevels === true,
          ),
        );
      }
      if (isOpen === true) {
        this.openNodes.add(nodeId);
      }
      if (cooldownSeconds !== undefined) {
        this.coolDown(nodeId, cooldownSeconds);
      }
    }
    if (options.session !== undefined) {
      this.start(options.session.networkId, options.session.isBreached ?? false);
      this.session!.datapadName = options.datapadName ?? null;
    }
    if (options.remoteSession !== undefined) {
      this.breach(options.remoteSession);
    }
  }

  /** Interrupts the next request with this method and address after the device's, such as `POST /breach/datapad`. */
  interrupt(request: string, interruption: Interruption): this {
    this.interruptions.set(request, [...(this.interruptions.get(request) ?? []), interruption]);
    return this;
  }

  handles(path: string): boolean {
    return (
      [hackingSessionPath, remoteNetworksPath, remoteBreachPath].includes(path) ||
      path === breachPath ||
      path.startsWith(`${breachPath}/`) ||
      accessPattern.test(path)
    );
  }

  get isOpen(): boolean {
    return this.session !== null;
  }

  /** How often the page has read its session. */
  get contactCount(): number {
    return this.contacts;
  }

  /** A challenge on the network, or on something inside it, was won. */
  breach(targetId: string): void {
    const remote = this.options.remoteNetworks?.find(({ networkId }) => networkId === targetId);
    if (this.session?.networkId === targetId) {
      this.session.isBreached = true;
    } else if (remote !== undefined) {
      this.start(targetId, true, remote);
    }
    if (this.findNode(targetId) !== undefined) {
      this.openNodes.add(targetId);
    }
    this.storages.forEach((storage) => storage.hack(targetId));
    this.inboxes.forEach((inbox) => inbox.hack(targetId));
    this.news.hack(targetId);
  }

  /** A challenge on a node was lost, so the hacker has to wait. */
  coolDown(targetId: string, seconds: number): void {
    this.cooldowns.set(targetId, this.now() + seconds * 1000);
  }

  /** The session ends without the page, or another screen of the device ended it. */
  end(): void {
    this.session = null;
  }

  /** The last bridge to the network is gone. */
  removeBridge(networkId: string): void {
    this.bridgesRemoved.add(networkId);
  }

  /** Lets another hacker in on this device, as another tab does. */
  start(networkId: string, isBreached = false, remote: FakeRemoteNetwork | null = null): void {
    this.sessionCount += 1;
    this.session = {
      sessionId: `hacking-session-${this.sessionCount}`,
      networkId,
      remote,
      isBreached: isBreached || this.level === 0,
      datapadName: null,
    };
  }

  /** @throws a `TypeError`, as `fetch` does, when the request or its answer is lost. */
  answer(method: string, { pathname: path, searchParams }: URL, body: unknown): Response {
    const networkId = accessPattern.exec(path)?.[1];
    const request = `${method} ${networkId === undefined ? path.slice(devicePath.length) : '/hacking-access'}`;
    const interruption = this.interruptions.get(request)?.shift();
    if (typeof interruption === 'object') {
      return errorResponse(interruption.status, interruption.code);
    }
    if (interruption === 'requestLost') {
      throw new TypeError('Failed to fetch');
    }
    const answer = this.carryOut(request, networkId, searchParams, body);
    if (interruption === 'answerLost') {
      throw new TypeError('Failed to fetch');
    }
    return answer;
  }

  private carryOut(
    request: string,
    networkId: string | undefined,
    query: URLSearchParams,
    body: unknown,
  ): Response {
    if (request === 'POST /hacking-access') {
      this.start(networkId ?? '');
      return sirenResponse(this.sessionEntity(this.session!), 201);
    }
    if (request === 'DELETE /hacking-session') {
      this.end();
      return new Response(null, { status: 204 });
    }
    if (request === 'DELETE /remote-breach') {
      if (this.session?.remote != null) {
        this.end();
      }
      return new Response(null, { status: 204 });
    }
    if (request === 'GET /computer/remote-networks') {
      return sirenResponse(this.remoteNetworksEntity());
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
      case 'POST /breach/copies':
        return this.copy(session, body as CopyBody);
      case 'GET /breach/nodes':
        return sirenResponse(this.nodePage(query.get('search') ?? '', Number(query.get('page'))));
      default:
        return this.answerNews(request, body) ?? this.answerNode(request, query);
    }
  }

  /** The same request id copies once, as on the server. */
  private copy(
    { datapadName }: Session,
    { requestId, sourceId, attachmentId }: CopyBody,
  ): Response {
    const known = this.copies.get(requestId);
    if (known === undefined) {
      if (
        ![...this.storages.values()].some((storage) => storage.isReadable(sourceId)) &&
        ![...this.inboxes.values()].some((inbox) => inbox.isReadable(sourceId, attachmentId))
      ) {
        return errorResponse(404, 'errors.notFound');
      }
      if (datapadName === null) {
        return errorResponse(410, 'errors.datapadNoLongerWorks');
      }
      this.copies.set(requestId, datapadName);
    }
    return sirenResponse({
      class: ['breach-copy'],
      properties: { datapadName: known ?? datapadName },
      links: [{ rel: [breachRelation], href: breachPath }],
    });
  }

  /** @returns `null` for a request about something else. */
  private answerNews(request: string, body: unknown): Response | null {
    const [, method = '', route = ''] = /^(GET|POST) \/breach\/news(\/.+)?$/.exec(request) ?? [];
    return method === '' ? null : this.news.answer(method, route, body);
  }

  private answerFiles(nodeId: string, fileId: string | undefined, command = ''): Response {
    const storage = this.storages.get(nodeId);
    if (storage === undefined) {
      return errorResponse(404, 'errors.notFound');
    }
    if (!this.openNodes.has(nodeId)) {
      return errorResponse(403, 'errors.nodeNotOpen');
    }
    return fileId === undefined ? storage.list() : storage.answerFile(fileId, command);
  }

  private answerMessages(nodeId: string, item: string, command: string, page: number): Response {
    const inbox = this.inboxes.get(nodeId);
    if (inbox === undefined) {
      return errorResponse(404, 'errors.notFound');
    }
    if (!this.openNodes.has(nodeId)) {
      return errorResponse(403, 'errors.nodeNotOpen');
    }
    return command === '' && (item === 'inbox' || item === 'sent')
      ? inbox.list(item, page)
      : inbox.answerMessage(item, command);
  }

  private answerNode(request: string, query: URLSearchParams): Response {
    const [messages, inboxId = '', item = '', messageCommand = ''] =
      /^(?:GET|POST) \/breach\/nodes\/([^/]+)\/messages\/([^/]+)(?:\/(open|decoding))?$/.exec(
        request,
      ) ?? [];
    if (messages !== undefined) {
      return this.answerMessages(
        decodeURIComponent(inboxId),
        decodeURIComponent(item),
        messageCommand,
        Number(query.get('page')),
      );
    }
    const [files, filesNodeId = '', fileId, command] =
      /^(?:GET|POST) \/breach\/nodes\/([^/]+)\/files(?:\/([^/]+)\/(open|decoding))?$/.exec(
        request,
      ) ?? [];
    if (files !== undefined) {
      return this.answerFiles(decodeURIComponent(filesNodeId), fileId, command);
    }
    const [, method, nodeId = '', open] =
      /^(GET|POST) \/breach\/nodes\/([^/]+)(\/open)?$/.exec(request) ?? [];
    const node = this.findNode(decodeURIComponent(nodeId));
    if (node === undefined || (method === 'POST') !== (open !== undefined)) {
      return errorResponse(404, 'errors.notFound');
    }
    if (method === 'POST' && (node.level ?? 0) === 0) {
      this.openNodes.add(node.nodeId);
    }
    if (!this.openNodes.has(node.nodeId)) {
      return errorResponse(403, method === 'POST' ? 'errors.nodeProtected' : 'errors.nodeNotOpen');
    }
    return sirenResponse({
      ...this.nodeEntity(node),
      links: [
        { rel: ['self'], href: nodeHref(node) },
        { rel: [breachNodesRelation], href: nodesPath },
        { rel: [breachRelation], href: breachPath },
        ...(node.kind === 'storage'
          ? [{ rel: [breachFilesRelation], href: `${nodeHref(node)}/files` }]
          : this.inboxes.get(node.nodeId)!.viewLinks),
      ],
    });
  }

  private findNode(nodeId: string): FakeBreachNode | undefined {
    return this.options.nodes?.find((node) => node.nodeId === nodeId);
  }

  /** Answers a page past the end with the last one, as the server does. */
  private nodePage(search: string, page: number) {
    const found = (this.options.nodes ?? []).filter(({ label }) =>
      label.toLowerCase().includes(search.toLowerCase()),
    );
    const pageCount = Math.max(1, Math.ceil(found.length / nodePageSize));
    const pageNumber = Math.min(Math.max(1, page), pageCount);
    const hrefTo = (target: number) =>
      `${nodesPath}?${new URLSearchParams({ page: String(target), search }).toString()}`;
    return {
      class: ['breach-nodes', 'collection'],
      properties: { pageNumber, pageCount, totalCount: found.length },
      entities: found
        .slice((pageNumber - 1) * nodePageSize, pageNumber * nodePageSize)
        .map((node) => ({ rel: ['item'], href: nodeHref(node), ...this.nodeEntity(node) })),
      links: [
        { rel: ['self'], href: hrefTo(pageNumber) },
        ...(pageNumber > 1 ? [{ rel: ['prev'], href: hrefTo(pageNumber - 1) }] : []),
        ...(pageNumber < pageCount ? [{ rel: ['next'], href: hrefTo(pageNumber + 1) }] : []),
        { rel: [breachRelation], href: breachPath },
      ],
    };
  }

  private nodeEntity(node: FakeBreachNode) {
    const { nodeId, kind, label, level = 0 } = node;
    const isOpen = this.openNodes.has(nodeId);
    const wait = Math.ceil(((this.cooldowns.get(nodeId) ?? 0) - this.now()) / 1000);
    return {
      class: ['breach-node'],
      properties: {
        nodeId,
        kind,
        label,
        isProtected: level > 0,
        isOpen,
        ...(this.options.showsLevels === true ? { protectionLevel: level } : {}),
        ...(isOpen || wait <= 0 ? {} : { cooldownSeconds: wait }),
      },
      ...(isOpen || level > 0
        ? {}
        : {
            actions: [
              {
                name: 'open-node',
                href: `${nodeHref(node)}/open`,
                method: 'POST',
                type: 'application/json',
                title: 'Open',
              },
            ],
          }),
    };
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

  private remoteNetworksEntity() {
    const open = this.session?.remote;
    return {
      class: ['remote-networks', 'collection'],
      properties: open == null ? {} : { openNetworkId: open.networkId, openNetworkName: open.name },
      entities: (this.options.remoteNetworks ?? [])
        .filter(({ networkId }) => !this.bridgesRemoved.has(networkId))
        .map(({ networkId, name, level = 1 }) => ({
          class: ['remote-network'],
          rel: ['item'],
          properties: {
            networkId,
            name,
            ...(this.options.showsLevels === true ? { protectionLevel: level } : {}),
          },
        })),
      links: [{ rel: ['self'], href: remoteNetworksPath }],
    };
  }

  private sessionEntity({ sessionId, networkId, remote, isBreached }: Session) {
    return {
      class: ['hacking-session'],
      properties: {
        sessionId,
        networkId,
        networkCode: networkId,
        isBreached,
        isRemote: remote !== null,
        expiresAtUtc: '2027-05-02T04:00:00Z',
        ...(this.options.showsLevels === true ? { protectionLevel: this.level } : {}),
      },
      ...(remote === null
        ? {}
        : {
            entities: [
              {
                class: ['device-network'],
                rel: ['urn:scifilarnetwork:rels:network'],
                properties: {
                  networkId,
                  code: networkId,
                  name: remote.name,
                  theme: remote.theme ?? 'red',
                },
                ...(remote.backgroundImageHref === undefined
                  ? {}
                  : {
                      links: [{ rel: [backgroundImageRelation], href: remote.backgroundImageHref }],
                    }),
              },
            ],
          }),
      links: [
        { rel: ['self'], href: hackingSessionPath },
        { rel: [deviceRelation], href: devicePath },
        { rel: [hackingChallengesRelation], href: hackingChallengesPath },
        ...(isBreached ? [{ rel: [breachRelation], href: breachPath }] : []),
      ],
      actions: [leaveActionOf(remote)],
    };
  }
}

function nodeHref({ nodeId }: FakeBreachNode): string {
  return `${nodesPath}/${encodeURIComponent(nodeId)}`;
}

function leaveActionOf(remote: FakeRemoteNetwork | null) {
  return {
    name: 'leave',
    href: remote === null ? hackingSessionPath : remoteBreachPath,
    method: 'DELETE',
    type: 'application/json',
    title: 'Leave',
  };
}

function breachEntity({ networkId, remote, datapadName }: Session) {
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
      { rel: [breachNodesRelation], href: nodesPath },
      { rel: [breachNewsRelation], href: breachNewsPath },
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
      leaveActionOf(remote),
    ],
  };
}
