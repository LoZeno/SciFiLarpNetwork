import {
  computerRelation,
  datapadReaderRelation,
  mediaContentRelation,
  openedDatapadRelation,
} from '../../src/api/siren';
import { fakeBlocks, type Interruption } from './fakeContacts';
import { computerPath } from './fakeEncryption';
import { mediaContentPath, type FakeStorage } from './fakeStorage';
import { errorResponse, sirenResponse } from './sirenResources';

export const datapadsPath = '/api/v1/device/datapads';

/** Where the Computer opens datapads to hack them. */
export const computerDatapadsPath = `${computerPath}/datapad-openings`;

/** Offered on the session of every character. */
export const datapadsFeature = {
  relation: datapadReaderRelation,
  title: 'Datapads',
  href: datapadsPath,
};

export interface FakeDatapadItem {
  readonly kind: 'folder' | 'file';
  readonly itemId: string;
  readonly parentFolderId: string | null;
  /** A folder's name or a file's title. */
  readonly name: string;
  readonly body: string;
  readonly createdAtUtc: string;
  readonly isLocked: boolean;
  /** The level of its lock, for a hacker who may know it. */
  readonly level?: number;
}

/** The QR code of the sample datapad's card. */
export const sampleQrCode = '0123456789abcdef0123456789abcdef';

/** The QR code of an item's card. */
export const itemQrCode = 'aaaabbbbccccddddeeeeffff00001111';

export interface FakeDatapad {
  readonly datapadId: string;
  readonly name: string;
  readonly accessCode: string;
  /** The QR code of its one card. */
  readonly qrCode: string;
  readonly isCardActive: boolean;
  readonly isProtected: boolean;
  /** The level that protects it, for a hacker who may know it. */
  readonly level?: number;
  readonly items: readonly FakeDatapadItem[];
}

export function datapadFolder(values: Partial<FakeDatapadItem> = {}): FakeDatapadItem {
  return {
    kind: 'folder',
    itemId: 'folder-reports',
    parentFolderId: null,
    name: 'Reports',
    body: '',
    createdAtUtc: '2026-05-01T10:00:00Z',
    isLocked: false,
    ...values,
  };
}

export function datapadFile(values: Partial<FakeDatapadItem> = {}): FakeDatapadItem {
  return {
    ...datapadFolder(),
    kind: 'file',
    itemId: 'file-log',
    name: 'Day one',
    body: 'The engine is **cold**.',
    createdAtUtc: '2026-05-01T11:00:00Z',
    ...values,
  };
}

export function sampleDatapad(values: Partial<FakeDatapad> = {}): FakeDatapad {
  return {
    datapadId: 'datapad-log',
    name: "Captain's log",
    accessCode: 'LOG123',
    qrCode: sampleQrCode,
    isCardActive: true,
    isProtected: false,
    items: [datapadFolder(), datapadFile()],
    ...values,
  };
}

const maximumWrongCodes = 10;

/** The server's datapads as a player opens them; what a player saves goes to `storage`. */
export class FakeDatapads {
  private readonly openings = new Map<string, { readonly name: string; readonly code: string }>();
  private readonly interruptions = new Map<string, Interruption[]>();
  /** The datapads, folders and files the character hacked. */
  private readonly hacked = new Set<string>();
  private readonly decoded = new Set<string>();
  private wrongCodes = 0;

  constructor(
    private stored: readonly FakeDatapad[] = [],
    private readonly storage?: FakeStorage,
  ) {}

  /** A game master's change to the datapad of that name. */
  change(name: string, values: Partial<FakeDatapad>): void {
    this.stored = this.stored.map((datapad) =>
      datapad.name === name ? { ...datapad, ...values } : datapad,
    );
  }

  /** A challenge against the datapad, folder or file with this id succeeds. */
  hack(targetId: string): void {
    this.hacked.add(targetId);
    this.stored = this.stored.map((datapad) => ({
      ...datapad,
      isProtected: datapad.isProtected && datapad.datapadId !== targetId,
      items: datapad.items.map((item) =>
        item.itemId === targetId ? { ...item, isLocked: false } : item,
      ),
    }));
  }

  handles(path: string): boolean {
    return path.startsWith(datapadsPath) || path.startsWith(computerDatapadsPath);
  }

  /**
   * Interrupts the next request with this method and route after the datapads address, such as `POST /openings`,
   * `GET /openings/:id`, `GET /openings/:id/files/:id` or `POST /openings/:id/files/:id/saved-copies`. The same openings on the
   * Computer are `POST /computer/openings` and `GET /computer/openings/:id`.
   */
  interrupt(request: string, interruption: Interruption): this {
    this.interruptions.set(request, [...(this.interruptions.get(request) ?? []), interruption]);
    return this;
  }

  /** @throws a `TypeError`, as `fetch` does, when the request or its answer is lost. */
  answer(method: string, path: string, body: unknown): Response {
    const route = path.startsWith(computerDatapadsPath)
      ? path.replace(computerDatapadsPath, '/computer/openings')
      : path.slice(datapadsPath.length);
    const request = `${method} ${route.replace(/\/(openings|files)\/[^/]+/g, '/$1/:id')}`.trim();
    const interruption = this.interruptions.get(request)?.shift();
    if (interruption === 'requestLost') {
      throw new TypeError('Failed to fetch');
    }
    if (typeof interruption === 'object') {
      return errorResponse(interruption.status, interruption.code);
    }
    const response = this.carryOut(
      method,
      route,
      (body ?? {}) as Readonly<Record<string, unknown>>,
    );
    if (interruption === 'answerLost') {
      throw new TypeError('Failed to fetch');
    }
    return response;
  }

  private carryOut(
    method: string,
    route: string,
    values: Readonly<Record<string, unknown>>,
  ): Response {
    const accessCode = typeof values.accessCode === 'string' ? values.accessCode : '';
    if (`${method} ${route}` === 'GET ') {
      return sirenResponse(readerResource);
    }
    if (`${method} ${route}` === 'POST /openings') {
      return this.open(accessCode, openedResource);
    }
    if (`${method} ${route}` === 'POST /computer/openings') {
      return this.open(accessCode, hackedResource);
    }
    const [, onComputer, openingId = '', fileId, command] =
      /^(\/computer)?\/openings\/([^/]+)(?:\/files\/([^/]+)(?:\/(saved-copies|decoding))?)?$/.exec(
        route,
      ) ?? [];
    const opening = this.openings.get(openingId);
    const datapad = this.stored.find(
      ({ name, accessCode, qrCode, isCardActive }) =>
        name === opening?.name &&
        (accessCode === opening.code || (qrCode === opening.code && isCardActive)),
    );
    if (datapad === undefined) {
      return errorResponse(410, 'errors.datapadNoLongerWorks');
    }
    if (fileId === undefined) {
      return sirenResponse(
        (onComputer === undefined ? openedResource : hackedResource)(openingId, datapad),
      );
    }
    const file = visibleItems(datapad).find(
      ({ kind, itemId, isLocked }) => kind === 'file' && itemId === fileId && !isLocked,
    );
    if (file === undefined) {
      return errorResponse(404, 'errors.notFound');
    }
    switch (command) {
      case undefined: {
        const isHacked = this.isHacked(datapad, file);
        const isDecodingDue = isHacked && !this.decoded.has(file.itemId);
        return sirenResponse(fileResource(openingId, file, isHacked, isDecodingDue));
      }
      case 'decoding':
        this.decoded.add(file.itemId);
        return new Response(null, { status: 204 });
      default:
        return (
          this.storage?.saveCopy(values, file.itemId, file.name, file.body) ??
          errorResponse(404, 'errors.notFound')
        );
    }
  }

  /** Whether a hack of the item, or of something it is in, let the character read it. */
  private isHacked(datapad: FakeDatapad, { itemId, parentFolderId }: FakeDatapadItem): boolean {
    const parent = datapad.items.find((item) => item.itemId === parentFolderId);
    return (
      this.hacked.has(itemId) ||
      (parent === undefined ? this.hacked.has(datapad.datapadId) : this.isHacked(datapad, parent))
    );
  }

  private open(typed: string, resource: OpeningResource): Response {
    const code = typed.trim();
    return /^[0-9a-f]{32}$/i.test(code)
      ? this.openByCard(code.toLowerCase(), resource)
      : this.openByAccessCode(code.toUpperCase(), resource);
  }

  private openByCard(code: string, resource: OpeningResource): Response {
    const datapad = this.stored.find(({ qrCode }) => qrCode === code);
    if (datapad === undefined) {
      return code === itemQrCode
        ? errorResponse(409, 'errors.notADatapad')
        : errorResponse(404, 'errors.codeNotRecognized');
    }
    return datapad.isCardActive
      ? this.opened(datapad, code, resource)
      : errorResponse(410, 'errors.datapadNoLongerWorks');
  }

  private openByAccessCode(code: string, resource: OpeningResource): Response {
    if (this.wrongCodes >= maximumWrongCodes) {
      return errorResponse(429, 'errors.tooManyAccessCodeAttempts');
    }
    const datapad = this.stored.find(({ accessCode }) => accessCode === code);
    if (datapad === undefined) {
      this.wrongCodes += 1;
      return errorResponse(404, 'errors.codeNotRecognized');
    }
    return this.opened(datapad, code, resource);
  }

  private opened(datapad: FakeDatapad, code: string, resource: OpeningResource): Response {
    const openingId = `opening-${this.openings.size + 1}`;
    this.openings.set(openingId, { name: datapad.name, code });
    return sirenResponse(resource(openingId, datapad), 201);
  }
}

/** As the server: nothing of a protected datapad, and nothing of what a locked folder holds. */
function visibleItems({ isProtected, items }: FakeDatapad): readonly FakeDatapadItem[] {
  const isHidden = ({ parentFolderId }: FakeDatapadItem): boolean => {
    const parent = items.find(({ itemId }) => itemId === parentFolderId);
    return parent !== undefined && (parent.isLocked || isHidden(parent));
  };
  return isProtected ? [] : items.filter((item) => !isHidden(item));
}

function action(name: string, href: string, field: string) {
  return {
    name,
    title: name,
    href,
    method: 'POST',
    type: 'application/json',
    fields: [{ name: field, type: 'text' }],
  };
}

const readerResource = {
  class: ['datapad-reader'],
  properties: { maximumCodeLength: 32 },
  links: [{ rel: ['self'], href: datapadsPath }],
  actions: [action('open-datapad', `${datapadsPath}/openings`, 'accessCode')],
};

type OpeningResource = (openingId: string, datapad: FakeDatapad) => object;

/** As the Computer shows it: with what a challenge is started on, and nowhere to read a file. */
function hackedResource(openingId: string, datapad: FakeDatapad) {
  const { properties, entities } = openedResource(openingId, datapad);
  return {
    class: ['hacked-datapad'],
    properties: {
      ...properties,
      datapadId: datapad.datapadId,
      ...(datapad.isProtected ? { level: datapad.level } : {}),
    },
    entities: visibleItems(datapad).map((item, index) => ({
      ...entities[index],
      href: undefined,
      properties: {
        ...entities[index]?.properties,
        ...(item.isLocked ? { level: item.level } : {}),
      },
    })),
    links: [
      { rel: ['self'], href: `${computerDatapadsPath}/${openingId}` },
      { rel: [computerRelation], href: computerPath },
      { rel: [openedDatapadRelation], href: `${datapadsPath}/openings/${openingId}` },
    ],
  };
}

function openedResource(openingId: string, datapad: FakeDatapad) {
  const href = `${datapadsPath}/openings/${openingId}`;
  return {
    class: ['opened-datapad'],
    properties: { openingId, name: datapad.name, isProtected: datapad.isProtected },
    entities: visibleItems(datapad).map((item) => ({
      rel: [`urn:scifilarnetwork:rels:datapad-${item.kind}`],
      class: [`datapad-${item.kind}`],
      ...(item.kind === 'file' && !item.isLocked ? { href: `${href}/files/${item.itemId}` } : {}),
      properties: {
        ...(item.kind === 'file'
          ? { fileId: item.itemId, title: item.name }
          : { folderId: item.itemId, name: item.name }),
        parentFolderId: item.parentFolderId,
        isLocked: item.isLocked,
        createdAtUtc: item.createdAtUtc,
      },
    })),
    links: [
      { rel: ['self'], href },
      { rel: [datapadReaderRelation], href: datapadsPath },
    ],
  };
}

function fileResource(
  openingId: string,
  file: FakeDatapadItem,
  isHacked: boolean,
  isDecodingDue: boolean,
) {
  const href = `${datapadsPath}/openings/${openingId}/files/${file.itemId}`;
  return {
    class: ['datapad-file'],
    properties: {
      fileId: file.itemId,
      title: file.name,
      createdAtUtc: file.createdAtUtc,
      bodyBlocks: fakeBlocks(file.body),
      isHacked,
    },
    links: [
      { rel: ['self'], href },
      { rel: [mediaContentRelation], href: mediaContentPath },
    ],
    actions: [
      action('save-to-storage', `${href}/saved-copies`, 'requestId'),
      ...(isDecodingDue
        ? [
            {
              name: 'mark-decoded',
              title: 'mark-decoded',
              href: `${href}/decoding`,
              method: 'POST',
              type: 'application/json',
            },
          ]
        : []),
    ],
  };
}
