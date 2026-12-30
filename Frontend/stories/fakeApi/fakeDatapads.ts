import {
  computerRelation,
  datapadReaderRelation,
  encryptionLevelsRelation,
  mediaContentRelation,
  openedDatapadRelation,
} from '../../src/api/siren';
import { fakeBlocks, type Interruption } from './fakeContacts';
import { computerPath, fakeChoices, type FakeEncryptionOptions } from './fakeEncryption';
import { mediaContentPath, type FakeStorage } from './fakeStorage';
import { errorResponse, sirenResponse } from './sirenResources';

export const datapadsPath = '/api/v1/device/datapads';

/** Where the Computer opens datapads to hack them. */
export const computerDatapadsPath = `${computerPath}/datapad-openings`;

/** Where the Computer opens datapads to encrypt them. */
export const datapadsToEncryptPath = `${computerPath}/datapads-to-encrypt`;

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
  /** Its version on the server; 1 when absent. */
  readonly version?: number;
  /** Its encryption level, shown on its lock as to a hacker who may know it. */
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
  /** Whether players may delete its files (SPEC-66); read-only when absent. */
  readonly isReadWrite?: boolean;
  /** Its encryption level, shown on its lock as to a hacker who may know it. */
  readonly level?: number;
  /** Its version on the server; 1 when absent. */
  readonly version?: number;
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
  /** The item each delete request deleted; `null` for a request closed before it deleted anything. */
  private readonly deletions = new Map<string, string | null>();
  /** The item each encryption request encrypted, and its level. */
  /** The encryption games that were started, by the item and its version. */
  private readonly startedGames = new Set<string>();
  private readonly encryptions = new Map<
    string,
    { readonly itemId: string; readonly level: number }
  >();
  private wrongCodes = 0;

  constructor(
    private stored: readonly FakeDatapad[] = [],
    private readonly storage?: FakeStorage,
    /** The level of the signed-in character, and the pace of the minigame. */
    private encryption: FakeEncryptionOptions = {},
  ) {}

  /** Such as other times, after a game master changed the settings or files were removed. */
  changeEncryption(changes: FakeEncryptionOptions): void {
    this.encryption = { ...this.encryption, ...changes };
  }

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
    return [datapadsPath, computerDatapadsPath, datapadsToEncryptPath].some((handled) =>
      path.startsWith(handled),
    );
  }

  /**
   * Interrupts the next request with this method and route after the datapads address, such as `POST /openings`,
   * `GET /openings/:id`, `GET /openings/:id/files/:id`, `POST /openings/:id/files/:id/saved-copies` or
   * `DELETE /openings/:id/folders/:id`. The same openings on the Computer are `POST /computer/openings` and `GET /computer/openings/:id`,
   * and to encrypt `POST /to-encrypt`, `GET /to-encrypt/:id`, `GET /to-encrypt/:id/items/:id/levels`,
   * `POST /to-encrypt/:id/items/:id/encryption-start` and `POST /to-encrypt/:id/items/:id/encryption`.
   */
  interrupt(request: string, interruption: Interruption): this {
    this.interruptions.set(request, [...(this.interruptions.get(request) ?? []), interruption]);
    return this;
  }

  /** @throws a `TypeError`, as `fetch` does, when the request or its answer is lost. */
  answer(method: string, path: string, body: unknown): Response {
    const route = path
      .replace(datapadsToEncryptPath, '/to-encrypt')
      .replace(computerDatapadsPath, '/computer/openings')
      .replace(datapadsPath, '');
    const request =
      `${method} ${route.replace(/\/(openings|files|folders|to-encrypt|items)\/[^/]+/g, '/$1/:id')}`.trim();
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
    if (`${method} ${route}` === 'POST /to-encrypt') {
      return this.open(accessCode, datapadToEncryptResource);
    }
    if (`${method} ${route}` === 'POST /closed-requests') {
      return this.close(values);
    }
    if (route.startsWith('/to-encrypt/')) {
      return this.carryOutToEncrypt(method, route, values);
    }
    const [, onComputer, openingId = '', fileId, command] =
      /^(\/computer)?\/openings\/([^/]+)(?:\/(?:files|folders)\/([^/]+)(?:\/(saved-copies|decoding))?)?$/.exec(
        route,
      ) ?? [];
    const datapad = this.findOpened(openingId);
    if (datapad === undefined) {
      return errorResponse(410, 'errors.datapadNoLongerWorks');
    }
    if (fileId === undefined) {
      return sirenResponse(
        (onComputer === undefined ? openedResource : hackedResource)(openingId, datapad),
      );
    }
    if (method === 'DELETE') {
      return this.delete(datapad, fileId, values);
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
        return sirenResponse(
          fileResource(
            openingId,
            file,
            this.lessProtectedCopy(datapad, file),
            isDecodingDue,
            datapad.isReadWrite === true,
          ),
        );
      }
      case 'decoding':
        this.decoded.add(file.itemId);
        return new Response(null, { status: 204 });
      default:
        return (
          this.storage?.saveCopy(
            values,
            file.itemId,
            file.name,
            file.body,
            this.levelOf(datapad, file),
          ) ?? errorResponse(404, 'errors.notFound')
        );
    }
  }

  /** @returns `undefined` when its code or card no longer opens it. */
  private findOpened(openingId: string): FakeDatapad | undefined {
    const opening = this.openings.get(openingId);
    return this.stored.find(
      ({ name, accessCode, qrCode, isCardActive }) =>
        name === opening?.name &&
        (accessCode === opening.code || (qrCode === opening.code && isCardActive)),
    );
  }

  private carryOutToEncrypt(
    method: string,
    route: string,
    values: Readonly<Record<string, unknown>>,
  ): Response {
    const [, openingId = '', itemId, command] =
      /^\/to-encrypt\/([^/]+)(?:\/items\/([^/]+)\/(levels|encryption-start|encryption))?$/.exec(
        route,
      ) ?? [];
    const datapad = this.findOpened(openingId);
    if (datapad === undefined) {
      return errorResponse(410, 'errors.datapadNoLongerWorks');
    }
    if (itemId === undefined) {
      return sirenResponse(datapadToEncryptResource(openingId, datapad));
    }
    if (method === 'POST' && command === 'encryption') {
      return this.encrypt(datapad, itemId, values);
    }
    const item = encryptableItem(datapad, itemId);
    if (datapad.isReadWrite !== true) {
      return errorResponse(409, 'errors.datapadReadOnly');
    }
    if (item === null) {
      return errorResponse(404, 'errors.notFound');
    }
    const game = `${item.itemId}-${item.version}`;
    if (command === 'encryption-start') {
      if (values.version !== item.version) {
        return errorResponse(409, 'errors.changedOnAnotherDevice');
      }
      if (fakeChoices(this.encryption, item.effectiveLevel + 1).length > 0) {
        this.startedGames.add(game);
      }
    }
    const gameId = this.startedGames.has(game) ? `game-${game}` : null;
    return sirenResponse(encryptionLevelsResource(openingId, item, this.encryption, gameId));
  }

  /** As the server: a known request id first, then the refusals in its order. */
  private encrypt(
    datapad: FakeDatapad,
    itemId: string,
    values: Readonly<Record<string, unknown>>,
  ): Response {
    const requestId = String(values.requestId);
    const level = Number(values.level);
    const known = this.encryptions.get(requestId);
    if (known !== undefined) {
      return known.itemId === itemId && known.level === level
        ? sirenResponse(encryptedResource(itemId, level))
        : errorResponse(409, 'errors.requestIdInUse');
    }
    if (datapad.isReadWrite !== true) {
      return errorResponse(409, 'errors.datapadReadOnly');
    }
    const item = encryptableItem(datapad, itemId);
    if (item === null || values.version !== item.version) {
      return errorResponse(409, 'errors.changedOnAnotherDevice');
    }
    if (level < 1 || level > (this.encryption.level ?? 1)) {
      return errorResponse(403, 'errors.encryptionLevelNotAllowed');
    }
    if (level <= item.effectiveLevel) {
      return errorResponse(409, 'errors.changedOnAnotherDevice');
    }
    this.encryptions.set(requestId, { itemId, level });
    const version = item.version + 1;
    this.change(
      datapad.name,
      itemId === datapad.datapadId
        ? { level, version }
        : {
            items: datapad.items.map((other) =>
              other.itemId === itemId ? { ...other, level, version } : other,
            ),
          },
    );
    return sirenResponse(encryptedResource(itemId, level));
  }

  /** As the server: a known request id first, then the refusals in its order. */
  private delete(
    datapad: FakeDatapad,
    itemId: string,
    values: Readonly<Record<string, unknown>>,
  ): Response {
    const requestId = String(values.requestId);
    const known = this.deletions.get(requestId);
    if (known !== undefined) {
      return known === itemId
        ? sirenResponse(deletedResource(itemId))
        : errorResponse(409, known === null ? 'errors.requestCancelled' : 'errors.requestIdInUse');
    }
    if (datapad.isReadWrite !== true) {
      return errorResponse(409, 'errors.datapadReadOnly');
    }
    const item = visibleItems(datapad).find((visible) => visible.itemId === itemId);
    if (item?.isLocked === true) {
      return errorResponse(404, 'errors.notFound');
    }
    if (item === undefined || values.version !== (item.version ?? 1)) {
      return errorResponse(409, 'errors.changedOnAnotherDevice');
    }
    if (datapad.items.some(({ parentFolderId }) => parentFolderId === itemId)) {
      return errorResponse(409, 'errors.datapadFolderNotEmpty');
    }
    this.deletions.set(requestId, itemId);
    this.change(datapad.name, { items: datapad.items.filter((kept) => kept !== item) });
    return sirenResponse(deletedResource(itemId));
  }

  private close({ requestId }: Readonly<Record<string, unknown>>): Response {
    const known = this.deletions.get(String(requestId)) ?? null;
    this.deletions.set(String(requestId), known);
    return sirenResponse({
      class: ['closed-request'],
      properties: { succeeded: known !== null, itemId: known },
    });
  }

  private levelOf(datapad: FakeDatapad, file: FakeDatapadItem): number {
    return Math.max(
      encryptableItem(datapad, file.itemId)?.effectiveLevel ?? 0,
      // What was hacked had a level, also when a story leaves out which.
      this.isHacked(datapad, file) ? 1 : 0,
    );
  }

  /** Tells no levels, as the game settings hide them from hackers unless a story says otherwise. */
  private lessProtectedCopy(datapad: FakeDatapad, file: FakeDatapadItem) {
    return this.levelOf(datapad, file) > (this.storage?.protectionLevel ?? 0)
      ? { lessProtectedCopy: {} }
      : {};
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

interface EncryptableItem {
  readonly itemKind: 'datapad' | 'datapadFolder' | 'datapadFile';
  readonly itemId: string;
  readonly name: string;
  readonly version: number;
  /** The highest level of the item and of everything it is in. */
  readonly effectiveLevel: number;
}

/** @returns `null` for an item that is not there or not open to the player. */
function encryptableItem(datapad: FakeDatapad, itemId: string): EncryptableItem | null {
  const { datapadId, name, isProtected, items } = datapad;
  if (itemId === datapadId) {
    return isProtected
      ? null
      : {
          itemKind: 'datapad',
          itemId,
          name,
          version: datapad.version ?? 1,
          effectiveLevel: datapad.level ?? 0,
        };
  }
  const item = visibleItems(datapad).find((visible) => visible.itemId === itemId);
  if (item === undefined || item.isLocked) {
    return null;
  }
  let effectiveLevel = datapad.level ?? 0;
  for (
    let step: FakeDatapadItem | undefined = item;
    step !== undefined;
    step = parentOf(step, items)
  ) {
    effectiveLevel = Math.max(effectiveLevel, step.level ?? 0);
  }
  return {
    itemKind: item.kind === 'folder' ? 'datapadFolder' : 'datapadFile',
    itemId,
    name: item.name,
    version: item.version ?? 1,
    effectiveLevel,
  };
}

function parentOf(
  { parentFolderId }: FakeDatapadItem,
  items: readonly FakeDatapadItem[],
): FakeDatapadItem | undefined {
  return items.find(({ itemId }) => itemId === parentFolderId);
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

function deleteAction(name: string, href: string, version: number) {
  return {
    ...action(name, href, 'requestId'),
    method: 'DELETE',
    fields: [
      { name: 'requestId', type: 'hidden' },
      { name: 'version', type: 'hidden', value: version },
    ],
  };
}

function deletedResource(itemId: string) {
  return { class: ['deleted-datapad-item'], properties: { itemId } };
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
      actions: undefined,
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

/** As **Encrypt a datapad** shows it: what can be encrypted links to its levels. */
function datapadToEncryptResource(openingId: string, datapad: FakeDatapad) {
  const href = `${datapadsToEncryptPath}/${openingId}`;
  const { properties, entities } = openedResource(openingId, datapad);
  const levelsLinks = (itemId: string) =>
    datapad.isReadWrite === true && encryptableItem(datapad, itemId) !== null
      ? [{ rel: [encryptionLevelsRelation], href: `${href}/items/${itemId}/levels` }]
      : [];
  return {
    class: ['datapad-to-encrypt'],
    properties: { ...properties, datapadId: datapad.datapadId },
    entities: visibleItems(datapad).map(({ itemId }, index) => ({
      ...entities[index],
      href: undefined,
      actions: undefined,
      links: levelsLinks(itemId),
    })),
    links: [
      { rel: ['self'], href },
      { rel: [computerRelation], href: computerPath },
      ...levelsLinks(datapad.datapadId),
    ],
  };
}

function encryptionLevelsResource(
  openingId: string,
  { itemKind, itemId, name, version, effectiveLevel }: EncryptableItem,
  options: FakeEncryptionOptions,
  gameId: string | null,
) {
  const choices = fakeChoices(options, effectiveLevel + 1);
  const href = `${datapadsToEncryptPath}/${openingId}/items/${itemId}`;
  return {
    class: ['datapad-encryption-levels'],
    properties: {
      itemKind,
      itemId,
      name,
      ...(gameId === null ? {} : { gameId }),
      choices,
      maxKeystrokesPerSecond: options.maxKeystrokesPerSecond ?? 3,
    },
    links: [{ rel: ['self'], href: `${href}/levels` }],
    actions:
      choices.length === 0
        ? []
        : [
            {
              ...action('start-datapad-encryption', `${href}/encryption-start`, 'version'),
              fields: [
                { name: 'version', type: 'hidden', value: version },
                { name: 'playedSeconds', type: 'hidden' },
              ],
            },
            {
              ...action('encrypt-datapad-item', `${href}/encryption`, 'requestId'),
              fields: [
                { name: 'requestId', type: 'hidden' },
                { name: 'level', type: 'number' },
                { name: 'version', type: 'hidden', value: version },
              ],
            },
          ],
  };
}

function encryptedResource(itemId: string, level: number) {
  return { class: ['encrypted-datapad-item'], properties: { itemId, level } };
}

function openedResource(openingId: string, datapad: FakeDatapad) {
  const href = `${datapadsPath}/openings/${openingId}`;
  return {
    class: ['opened-datapad'],
    properties: {
      openingId,
      name: datapad.name,
      isProtected: datapad.isProtected,
      isReadWrite: datapad.isReadWrite === true,
    },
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
        ...(item.isLocked ? {} : { version: item.version ?? 1 }),
      },
      ...(item.kind === 'folder' && !item.isLocked && datapad.isReadWrite === true
        ? {
            actions: [
              deleteAction(
                'delete-datapad-folder',
                `${href}/folders/${item.itemId}`,
                item.version ?? 1,
              ),
            ],
          }
        : {}),
    })),
    links: [
      { rel: ['self'], href },
      { rel: [datapadReaderRelation], href: datapadsPath },
    ],
    actions: [action('close-request', `${datapadsPath}/closed-requests`, 'requestId')],
  };
}

function fileResource(
  openingId: string,
  file: FakeDatapadItem,
  warning: object,
  isDecodingDue: boolean,
  isReadWrite: boolean,
) {
  const href = `${datapadsPath}/openings/${openingId}/files/${file.itemId}`;
  return {
    class: ['datapad-file'],
    properties: {
      fileId: file.itemId,
      title: file.name,
      createdAtUtc: file.createdAtUtc,
      bodyBlocks: fakeBlocks(file.body),
      ...warning,
      version: file.version ?? 1,
    },
    links: [
      { rel: ['self'], href },
      { rel: [mediaContentRelation], href: mediaContentPath },
    ],
    actions: [
      action('save-to-storage', `${href}/saved-copies`, 'requestId'),
      ...(isReadWrite ? [deleteAction('delete-datapad-file', href, file.version ?? 1)] : []),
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
