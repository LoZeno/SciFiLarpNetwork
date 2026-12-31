import { mediaContentRelation, storageRelation } from '../../src/api/siren';
import { fakeBlocks, type Interruption } from './fakeContacts';
import { FakeEncryption, type FakeComparison, type FakeEncryptedMove } from './fakeEncryption';
import { HeldAnswers } from './heldAnswers';
import { errorResponse, sirenResponse } from './sirenResources';

export const storagePath = '/api/v1/device/storage';
export const mediaContentPath = '/api/v1/device/media/{mediaId}/content';

/** Offered on the character session of every signed-in character. */
export const storageFeature = {
  relation: storageRelation,
  title: 'Storage',
  href: storagePath,
};

export interface FakeStorageItem {
  readonly kind: 'folder' | 'file';
  readonly itemId: string;
  readonly parentFolderId: string | null;
  /** A folder's name or a file's title. */
  readonly name: string;
  readonly body: string;
  readonly createdAtUtc: string;
  /** Left out when it never changed after it was created. */
  readonly changedAtUtc?: string;
  readonly version: number;
  /** The item's own level; not encrypted when left out. */
  readonly encryptionLevel?: number;
}

interface KnownRequest {
  readonly content: string;
  readonly result: FakeStorageItem | null;
}

type Values = Readonly<Record<string, unknown>>;

export function sampleFolder(values: Partial<FakeStorageItem> = {}): FakeStorageItem {
  return {
    kind: 'folder',
    itemId: 'folder-notes',
    parentFolderId: null,
    name: 'Notes',
    body: '',
    createdAtUtc: '2026-05-01T10:00:00Z',
    version: 2,
    ...values,
  };
}

export function sampleFile(values: Partial<FakeStorageItem> = {}): FakeStorageItem {
  return {
    kind: 'file',
    itemId: 'file-memo',
    parentFolderId: null,
    name: 'Memo',
    body: 'Meet at the **dock**.',
    createdAtUtc: '2026-05-01T11:00:00Z',
    version: 3,
    ...values,
  };
}

/** Names the whole Storage in an encryption request. */
const storageItemId = 'storage';

/** The server's Storage, kept in memory, with the tree and client request id rules of the real one. */
export class FakeStorage {
  private stored: readonly FakeStorageItem[];
  private readonly requests = new Map<string, KnownRequest>();
  private readonly interruptions = new Map<string, Interruption[]>();
  private readonly held = new HeldAnswers();
  private treeFromBefore: readonly FakeStorageItem[] | null = null;
  private added = 0;
  private version = 10;
  /** The level has its own version, so changed files never disturb a change of it. */
  private levelVersion = 1;

  constructor(
    items: readonly FakeStorageItem[] = [],
    private readonly encryption: FakeEncryption = new FakeEncryption(),
    private level = 0,
  ) {
    this.stored = items;
    encryption.compareWith((itemId, level, move) => this.compare(itemId, level, move));
  }

  get items(): readonly FakeStorageItem[] {
    return this.stored;
  }

  /** Changes or removes items as the same character would on another device. */
  changeElsewhere(change: (items: readonly FakeStorageItem[]) => readonly FakeStorageItem[]): void {
    this.stored = change(this.stored);
  }

  /** The level of the Storage itself. */
  get protectionLevel(): number {
    return this.level;
  }

  /** A game master, or the player themselves, gives the Storage a level. */
  setLevel(level: number): void {
    this.level = level;
    this.levelVersion += 1;
  }

  /** Answers the next tree read with the items as they are now, as a reload that has not landed yet would show. */
  answerNextTreeFromNow(): this {
    this.treeFromBefore = this.stored;
    return this;
  }

  /**
   * Interrupts the next request with this method and route after the Storage address, such as `POST /files`,
   * `PUT /files/:id`, `POST /files/:id/move` or `DELETE /folders/:id`.
   */
  interrupt(request: string, interruption: Interruption): this {
    this.interruptions.set(request, [...(this.interruptions.get(request) ?? []), interruption]);
    return this;
  }

  /** Carries out the next request, named as in `interrupt`, but holds its answer until the returned function is called. */
  holdAnswer(request: string): () => void {
    return this.held.hold(request);
  }

  /** The highest level on the item's path below the Storage itself, which an attachment leaves behind. */
  levelWithinStorage(item: FakeStorageItem, changes: Partial<FakeStorageItem> = {}): number {
    const { encryptionLevel = 0, parentFolderId } = { ...item, ...changes };
    const parent = parentFolderId === null ? undefined : this.find('folder', parentFolderId);
    return Math.max(encryptionLevel, parent === undefined ? 0 : this.levelWithinStorage(parent));
  }

  /** The highest level on the item's path, as if it had `changes`; the Storage itself is its top. */
  effectiveLevel(item: FakeStorageItem, changes: Partial<FakeStorageItem> = {}): number {
    return Math.max(this.level, this.levelWithinStorage(item, changes));
  }

  hasFile(fileId: string): boolean {
    return this.find('file', fileId) !== undefined;
  }

  /**
   * **Save to Storage** from the mailbox: a new file at the top, with the copy's own request id, which the Storage's
   * close action settles.
   * @param source What is copied, so the same id for another source is refused.
   * @param sourceLevel A Storage below it refuses the copy until the player accepts that.
   */
  saveCopy(
    values: Values,
    source: string,
    title: string,
    body: string,
    sourceLevel: number,
  ): Response {
    if (typeof values.acceptsLessProtectedCopy !== 'boolean') {
      return errorResponse(400, 'errors.validation');
    }
    return this.once('copy', values, source, () =>
      this.level < sourceLevel && values.acceptsLessProtectedCopy !== true
        ? errorResponse(409, 'errors.copyLessProtected')
        : this.addCopy(title, body),
    );
  }

  /** @throws a `TypeError`, as `fetch` does, when the request or its answer is lost. */
  answer(method: string, path: string, body: unknown): Response | Promise<Response> {
    const route = path.slice(storagePath.length);
    const request = `${method} ${route.replace(/^\/(files|folders)\/[^/]+/, '/$1/:id')}`;
    const interruption = this.interruptions.get(request.trim())?.shift();
    if (interruption === 'requestLost') {
      throw new TypeError('Failed to fetch');
    }
    if (typeof interruption === 'object') {
      return errorResponse(interruption.status, interruption.code);
    }

    const values = (body ?? {}) as Values;
    const response = hasOnlyKnownFields(request.trim(), values)
      ? this.carryOut(method, route, values)
      : errorResponse(400, 'errors.validation');
    if (interruption === 'answerLost') {
      throw new TypeError('Failed to fetch');
    }
    return this.held.answer(request.trim(), response);
  }

  private carryOut(method: string, route: string, values: Values): Response {
    switch (`${method} ${route}`) {
      case 'GET ': {
        const tree = this.treeFromBefore ?? this.stored;
        this.treeFromBefore = null;
        return sirenResponse(storageResource(tree, this.level));
      }
      case 'POST /folders':
        return this.once('addFolder', values, '', () => this.add('folder', values));
      case 'POST /files':
        return this.once('addFile', values, '', () => this.add('file', values));
      case 'POST /encryption-requests':
        return this.encryption.create('storage', storageItemId);
      case 'POST /encryption':
        return this.once(encryptStorageKind, values, '', () => this.encryptStorage(values));
      case 'POST /closed-requests':
        return this.close(values);
      case 'POST /body-preview':
        return this.placesNewMedia(values)
          ? errorResponse(400, 'errors.playerMediaNotAllowed')
          : sirenResponse({
              class: ['content-preview'],
              properties: { blocks: fakeBody(text(values.body)) },
            });
    }

    const [, kindPath = '', itemId = '', rest = ''] =
      /^\/(files|folders)\/([^/]+)(\/move(?:\/encryption-requests)?|\/encryption-requests|\/encryption)?$/.exec(
        route,
      ) ?? [];
    const kind = kindPath === 'files' ? 'file' : 'folder';
    const label = kind === 'file' ? 'File' : 'Folder';
    switch (`${method}${rest}`) {
      case 'GET': {
        const item = this.find(kind, itemId);
        return item === undefined
          ? errorResponse(404, 'errors.notFound')
          : sirenResponse(fileResource(item));
      }
      case 'PUT':
        return this.once(kind === 'file' ? 'editFile' : 'renameFolder', values, itemId, () =>
          this.edit(kind, itemId, values),
        );
      case 'POST/move':
        return this.once(`move${label}`, values, itemId, () => this.move(kind, itemId, values));
      case 'POST/move/encryption-requests':
        return this.requestMove(kind, itemId, values);
      case 'POST/encryption-requests':
        return this.find(kind, itemId) === undefined
          ? errorResponse(404, 'errors.notFound')
          : this.encryption.create(kind, itemId);
      case 'POST/encryption':
        return this.once(`encrypt${label}`, values, itemId, () =>
          this.encrypt(kind, itemId, values),
        );
      case 'DELETE':
        return this.once(`remove${label}`, values, itemId, () => this.remove(kind, itemId, values));
      default:
        return errorResponse(405, 'errors.requestFailed');
    }
  }

  private once(
    kind: string,
    values: Values,
    itemId: string,
    change: () => FakeStorageItem | Response,
  ): Response {
    const key = `${kind} ${text(values.requestId)}`;
    const content = JSON.stringify([itemId, values]);
    const known = this.requests.get(key);
    if (known !== undefined) {
      if (known.result === null) {
        return errorResponse(409, 'errors.requestCancelled');
      }
      return known.content === content
        ? sirenResponse(savedResource(known.result, kind))
        : errorResponse(409, 'errors.requestIdInUse');
    }

    const result = change();
    if (result instanceof Response) {
      return result;
    }
    this.requests.set(key, { content, result });
    return sirenResponse(
      savedResource(result, kind),
      kind.startsWith('add') || kind === 'copy' ? 201 : 200,
    );
  }

  /** @returns the level of the folder when a file gains it by this move, or `null` when none does (SPEC-73). */
  private levelToEnter(item: FakeStorageItem, parentFolderId: string | null): number | null {
    const folder = parentFolderId === null ? undefined : this.find('folder', parentFolderId);
    if (folder === undefined) {
      return null;
    }
    const level = this.effectiveLevel(folder);
    return this.filesWithin(item).some((file) => this.effectiveLevel(file) < level) ? level : null;
  }

  private filesWithin(item: FakeStorageItem): readonly FakeStorageItem[] {
    return item.kind === 'file'
      ? [item]
      : this.stored
          .filter(({ parentFolderId }) => parentFolderId === item.itemId)
          .flatMap((child) => this.filesWithin(child));
  }

  private requestMove(kind: 'folder' | 'file', itemId: string, values: Values): Response {
    const item = this.find(kind, itemId);
    if (item === undefined) {
      return errorResponse(404, 'errors.notFound');
    }
    const parentFolderId = text(values.parentFolderId);
    const refusal = this.refusal(item.name, parentFolderId, itemId);
    if (refusal !== null) {
      return refusal;
    }
    const level = this.levelToEnter(item, parentFolderId);
    return level === null
      ? errorResponse(409, 'errors.encryptionLevelsChanged')
      : this.encryption.create(kind, itemId, { parentFolderId, level });
  }

  /** A copy whose title is already used at the top gets a number, as the copy rules of WEBFORM-08 say. */
  private addCopy(title: string, body: string): FakeStorageItem {
    const isUsed = (name: string) =>
      this.stored.some(
        (item) => item.parentFolderId === null && item.name.toLowerCase() === name.toLowerCase(),
      );
    let name = title;
    for (let number = 2; isUsed(name); number++) {
      name = `${title} (${number})`;
    }
    this.added += 1;
    const item: FakeStorageItem = {
      kind: 'file',
      itemId: `file-copy-${this.added}`,
      parentFolderId: null,
      name,
      body,
      createdAtUtc: new Date(Date.UTC(2026, 5, 1, 12, this.added)).toISOString(),
      version: this.nextVersion(),
    };
    this.stored = [...this.stored, item];
    return item;
  }

  /** As the server: a preview may keep the media of the file being edited, and a new file has none. */
  private placesNewMedia(values: Values): boolean {
    const edited = typeof values.fileId === 'string' ? this.find('file', values.fileId) : undefined;
    return placesMedia(text(values.body), mediaIds(edited?.body ?? ''));
  }

  private add(kind: 'folder' | 'file', values: Values): FakeStorageItem | Response {
    const name = text(kind === 'file' ? values.title : values.name).trim();
    const parentFolderId = typeof values.parentFolderId === 'string' ? values.parentFolderId : null;
    const refusal =
      (kind === 'file' ? fileRefusal(name, text(values.body), []) : null) ??
      this.refusal(name, parentFolderId, null);
    if (refusal !== null) {
      return refusal;
    }
    if (this.stored.length >= 200) {
      return errorResponse(409, 'errors.storageFull');
    }
    const folder = parentFolderId === null ? undefined : this.find('folder', parentFolderId);
    if (kind === 'file' && folder !== undefined && this.effectiveLevel(folder) > this.level) {
      return this.addCopy(name, text(values.body));
    }
    this.added += 1;
    const item: FakeStorageItem = {
      kind,
      itemId: `${kind}-added-${this.added}`,
      parentFolderId,
      name,
      body: text(values.body),
      createdAtUtc: new Date(Date.UTC(2026, 5, 1, 12, this.added)).toISOString(),
      version: this.nextVersion(),
    };
    this.stored = [...this.stored, item];
    return item;
  }

  private edit(
    kind: 'folder' | 'file',
    itemId: string,
    values: Values,
  ): FakeStorageItem | Response {
    const item = this.current(kind, itemId, values);
    if (item instanceof Response) {
      return item;
    }
    const name = text(kind === 'file' ? values.title : values.name).trim();
    const refusal =
      (kind === 'file' ? fileRefusal(name, text(values.body), mediaIds(item.body)) : null) ??
      this.refusal(name, item.parentFolderId, itemId);
    if (refusal !== null) {
      return refusal;
    }
    return this.replace(item, {
      name,
      body: text(values.body),
      changedAtUtc: new Date(Date.UTC(2026, 5, 2, 12, this.version)).toISOString(),
    });
  }

  private move(
    kind: 'folder' | 'file',
    itemId: string,
    values: Values,
  ): FakeStorageItem | Response {
    const item = this.current(kind, itemId, values);
    if (item instanceof Response) {
      return item;
    }
    const parentFolderId = typeof values.parentFolderId === 'string' ? values.parentFolderId : null;
    const refusal = this.refusal(item.name, parentFolderId, itemId);
    if (refusal !== null) {
      return refusal;
    }
    if (this.levelToEnter(item, parentFolderId) !== null) {
      const { encryptionRequestId } = values;
      if (encryptionRequestId === undefined) {
        return errorResponse(409, 'errors.encryptionNeeded');
      }
      if (
        this.encryption.approvedLevel(encryptionRequestId, itemId, parentFolderId ?? '') === null
      ) {
        return errorResponse(409, 'errors.encryptionProofInvalid');
      }
      this.encryption.use(encryptionRequestId);
    }
    return values.levelBefore === this.effectiveLevel(item) &&
      values.levelAfter === this.effectiveLevel(item, { parentFolderId })
      ? this.replace(item, { parentFolderId })
      : errorResponse(409, 'errors.encryptionLevelsChanged');
  }

  private compare(itemId: string, level: number, move?: FakeEncryptedMove): FakeComparison | null {
    if (itemId === storageItemId) {
      return { itemVersion: this.levelVersion, levelBefore: this.level, levelAfter: level };
    }
    const item = this.stored.find((other) => other.itemId === itemId);
    const isFolderGone =
      move !== undefined && this.find('folder', move.parentFolderId) === undefined;
    return item === undefined || isFolderGone
      ? null
      : {
          itemVersion: item.version,
          levelBefore: this.effectiveLevel(item),
          levelAfter: this.effectiveLevel(
            item,
            move === undefined
              ? { encryptionLevel: level }
              : { parentFolderId: move.parentFolderId },
          ),
        };
  }

  private encryptStorage(values: Values): FakeStorageItem | Response {
    const level = this.approvedLevel(storageItemId, values);
    if (level instanceof Response) {
      return level;
    }
    this.setLevel(level);
    return sampleFolder({ itemId: storageItemId, version: this.levelVersion });
  }

  /** Saves the level of the approved request, unless the owner confirmed something else than it does now. */
  private encrypt(
    kind: 'folder' | 'file',
    itemId: string,
    values: Values,
  ): FakeStorageItem | Response {
    const item = this.find(kind, itemId);
    if (item === undefined) {
      return errorResponse(404, 'errors.notFound');
    }
    const level = this.approvedLevel(itemId, values);
    return level instanceof Response ? level : this.replace(item, { encryptionLevel: level });
  }

  /** Uses up the approved request and gives its level, or the refusal. */
  private approvedLevel(itemId: string, values: Values): number | Response {
    const level = this.encryption.approvedLevel(values.encryptionRequestId, itemId);
    if (level === null) {
      return errorResponse(409, 'errors.encryptionProofInvalid');
    }
    if (!isAsShown(this.compare(itemId, level), values)) {
      return errorResponse(409, 'errors.encryptionLevelsChanged');
    }
    this.encryption.use(values.encryptionRequestId);
    return level;
  }

  private remove(
    kind: 'folder' | 'file',
    itemId: string,
    values: Values,
  ): FakeStorageItem | Response {
    const item = this.current(kind, itemId, values);
    if (item instanceof Response) {
      return item;
    }
    if (this.stored.some((other) => other.parentFolderId === itemId)) {
      return errorResponse(409, 'errors.storageFolderNotEmpty');
    }
    this.stored = this.stored.filter((other) => other !== item);
    return { ...item, version: this.nextVersion() };
  }

  private replace(item: FakeStorageItem, values: Partial<FakeStorageItem>): FakeStorageItem {
    const changed = { ...item, ...values, version: this.nextVersion() };
    this.stored = this.stored.map((other) => (other === item ? changed : other));
    return changed;
  }

  private close(values: Values): Response {
    const kind = text(values.action);
    const key = `${kind} ${text(values.requestId)}`;
    const result = this.requests.get(key)?.result ?? null;
    if (result === null) {
      this.requests.set(key, { content: '', result: null });
    }
    return sirenResponse({
      class: ['closed-request'],
      properties: {
        succeeded: result !== null,
        ...(result === null ? {} : { itemId: result.itemId, version: result.version }),
      },
      links: [{ rel: [storageRelation], href: storagePath }],
      actions: result === null || !hasItem(kind) ? [] : itemActions(result),
    });
  }

  private find(kind: 'folder' | 'file', itemId: string): FakeStorageItem | undefined {
    return this.stored.find((item) => item.kind === kind && item.itemId === itemId);
  }

  /** The item as the request saw it, or the refusal: changed on another device, or never there. */
  private current(
    kind: 'folder' | 'file',
    itemId: string,
    values: Values,
  ): FakeStorageItem | Response {
    const item = this.find(kind, itemId);
    return item !== undefined && item.version === values.version
      ? item
      : errorResponse(409, 'errors.changedOnAnotherDevice');
  }

  private refusal(
    name: string,
    parentFolderId: string | null,
    itemId: string | null,
  ): Response | null {
    if (name === '' || name.length > maximumNameLength) {
      return errorResponse(400, 'errors.invalidStorageName');
    }
    if (parentFolderId !== null && this.find('folder', parentFolderId) === undefined) {
      return errorResponse(409, 'errors.unknownStorageFolder');
    }
    return this.stored.some(
      (other) =>
        other.itemId !== itemId &&
        other.parentFolderId === parentFolderId &&
        other.name.toLowerCase() === name.toLowerCase(),
    )
      ? errorResponse(409, 'errors.storageNameUsedInFolder')
      : null;
  }

  private nextVersion(): number {
    this.version += 1;
    return this.version;
  }
}

const moveFields = [
  'requestId',
  'encryptionRequestId',
  'version',
  'parentFolderId',
  'levelBefore',
  'levelAfter',
];
const encryptionFields = [
  'requestId',
  'encryptionRequestId',
  'version',
  'levelBefore',
  'levelAfter',
];

const encryptStorageKind = 'encryptStorage';

/** Whether a finished request leaves a folder or file that can be changed. */
function hasItem(kind: string): boolean {
  return !kind.startsWith('remove') && kind !== encryptStorageKind;
}

/** Whether the owner confirmed what the approved level does now. */
export function isAsShown(now: FakeComparison | null, values: Values): boolean {
  return (
    now?.itemVersion === values.version &&
    now?.levelBefore === values.levelBefore &&
    now?.levelAfter === values.levelAfter
  );
}

const knownFields: Readonly<Record<string, readonly string[]>> = {
  'POST /folders': ['requestId', 'parentFolderId', 'name'],
  'POST /files': ['requestId', 'parentFolderId', 'title', 'body'],
  'PUT /folders/:id': ['requestId', 'version', 'name'],
  'PUT /files/:id': ['requestId', 'version', 'title', 'body'],
  'POST /folders/:id/move': moveFields,
  'POST /files/:id/move': moveFields,
  'POST /folders/:id/move/encryption-requests': ['parentFolderId'],
  'POST /files/:id/move/encryption-requests': ['parentFolderId'],
  'POST /folders/:id/encryption-requests': [],
  'POST /files/:id/encryption-requests': [],
  'POST /folders/:id/encryption': encryptionFields,
  'POST /files/:id/encryption': encryptionFields,
  'POST /encryption-requests': [],
  'POST /encryption': encryptionFields,
  'DELETE /folders/:id': ['requestId', 'version'],
  'DELETE /files/:id': ['requestId', 'version'],
  'POST /closed-requests': ['requestId', 'action'],
  'POST /body-preview': ['fileId', 'body'],
};

/** The real server refuses a field it does not know, as `errors.validation`. */
function hasOnlyKnownFields(request: string, values: Values): boolean {
  const known = knownFields[request];
  return known === undefined || Object.keys(values).every((field) => known.includes(field));
}

function text(value: unknown): string {
  return typeof value === 'string' ? value : '';
}

function itemHref({ kind, itemId }: Pick<FakeStorageItem, 'kind' | 'itemId'>): string {
  return `${storagePath}/${kind === 'file' ? 'files' : 'folders'}/${itemId}`;
}

function action(name: string, title: string, href: string, method: string) {
  return { name, title, href, method, type: 'application/json' };
}

function itemActions(item: Pick<FakeStorageItem, 'kind' | 'itemId'>) {
  const href = itemHref(item);
  const encryptActions = [
    action(`request-${item.kind}-encryption`, 'Encrypt', `${href}/encryption-requests`, 'POST'),
    action('request-move-encryption', 'Encrypt', `${href}/move/encryption-requests`, 'POST'),
    action(`encrypt-${item.kind}`, 'Confirm encryption', `${href}/encryption`, 'POST'),
  ];
  return item.kind === 'file'
    ? [
        action('edit-file', 'Edit file', href, 'PUT'),
        action('move-file', 'Move file', `${href}/move`, 'POST'),
        action('remove-file', 'Remove file', href, 'DELETE'),
        ...encryptActions,
      ]
    : [
        action('rename-folder', 'Rename folder', href, 'PUT'),
        action('move-folder', 'Move folder', `${href}/move`, 'POST'),
        action('remove-folder', 'Remove folder', href, 'DELETE'),
        ...encryptActions,
      ];
}

const maximumNameLength = 128;
const maximumBodyLength = 20000;

const mediaLink = { rel: [mediaContentRelation], href: mediaContentPath };

function storageResource(items: readonly FakeStorageItem[], protectionLevel: number) {
  return {
    class: ['storage'],
    properties: {
      storageId: 'storage-1',
      protectionLevel,
      maximumNameLength,
      maximumBodyLength,
      maximumItems: 200,
    },
    entities: items.map((item) =>
      item.kind === 'folder'
        ? {
            rel: ['urn:scifilarnetwork:rels:storage-folder'],
            class: ['storage-folder'],
            properties: summary(item),
            actions: itemActions(item),
          }
        : {
            rel: ['urn:scifilarnetwork:rels:storage-file'],
            class: ['storage-file'],
            href: itemHref(item),
            properties: summary(item),
          },
    ),
    links: [{ rel: ['self'], href: storagePath }, mediaLink],
    actions: [
      action('add-folder', 'New folder', `${storagePath}/folders`, 'POST'),
      action('add-file', 'New file', `${storagePath}/files`, 'POST'),
      action('preview-body', 'Preview', `${storagePath}/body-preview`, 'POST'),
      action('close-request', 'Close', `${storagePath}/closed-requests`, 'POST'),
      action('request-storage-encryption', 'Encrypt', `${storagePath}/encryption-requests`, 'POST'),
      action('encrypt-storage', 'Confirm encryption', `${storagePath}/encryption`, 'POST'),
    ],
  };
}

function summary(item: FakeStorageItem) {
  const common = {
    parentFolderId: item.parentFolderId,
    encryptionLevel: item.encryptionLevel ?? 0,
    createdAtUtc: item.createdAtUtc,
    changedAtUtc: item.changedAtUtc ?? item.createdAtUtc,
    version: item.version,
  };
  return item.kind === 'folder'
    ? { folderId: item.itemId, name: item.name, ...common }
    : { fileId: item.itemId, title: item.name, ...common };
}

/** The library media a body names, as `![text](media:id)`. */
function mediaIds(body: string): readonly string[] {
  return [...body.matchAll(/!\[[^\]]*\]\(media:([^)?]+)/g)].map(([, mediaId = '']) => mediaId);
}

/** As the server checks a file: its title, then its text, then the media it keeps. */
function fileRefusal(title: string, body: string, kept: readonly string[]): Response | null {
  if (title === '' || title.length > maximumNameLength) {
    return errorResponse(400, 'errors.invalidStorageName');
  }
  if (body.trim() === '' || body.length > maximumBodyLength || body.includes('\0')) {
    return errorResponse(400, 'errors.invalidStorageBody');
  }
  return placesMedia(body, kept) ? errorResponse(400, 'errors.playerMediaNotAllowed') : null;
}

/** Players upload no media: a body may keep the media its file already has, and nothing else. */
function placesMedia(body: string, kept: readonly string[]): boolean {
  return mediaIds(body).some((mediaId) => !kept.includes(mediaId));
}

/** A body that names `media:` shows it as a picture, or as a video when its text starts with `Video`. */
/** The blocks of a text that may also place pictures and videos. */
export function fakeBody(body: string) {
  const media = /^!\[([^\]]*)\]\(media:([^)?]+)(?:\?[^)]*)?\)$/;
  return body.split('\n\n').flatMap((paragraph): readonly unknown[] => {
    const [, mediaText = '', mediaId = ''] = media.exec(paragraph.trim()) ?? [];
    return mediaId === ''
      ? fakeBlocks(paragraph)
      : [
          {
            type: 'media',
            indent: 0,
            mediaId,
            mediaKind: mediaText.startsWith('Video') ? 'video' : 'picture',
            mediaText,
            videoOptions: [],
          },
        ];
  });
}

function fileResource(item: FakeStorageItem) {
  return {
    class: ['storage-file'],
    properties: {
      ...summary(item),
      body: item.body,
      bodyBlocks: fakeBody(item.body),
    },
    links: [{ rel: ['self'], href: itemHref(item) }, mediaLink],
    actions: itemActions(item),
  };
}

function savedResource(item: FakeStorageItem, kind: string) {
  return {
    class: ['saved-storage-item'],
    properties: { itemId: item.itemId, version: item.version },
    links: hasItem(kind)
      ? [{ rel: ['item'], href: itemHref(item) }]
      : [{ rel: [storageRelation], href: storagePath }],
    actions: hasItem(kind) ? itemActions(item) : [],
  };
}
