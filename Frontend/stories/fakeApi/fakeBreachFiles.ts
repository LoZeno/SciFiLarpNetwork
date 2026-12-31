import { breachFilesRelation, breachRelation, mediaContentRelation } from '../../src/api/siren';
import { fakeBody } from './fakeStorage';
import { breachPath, errorResponse, sirenResponse } from './sirenResources';

const mediaContentPath = '/api/v1/device/media/{mediaId}/content';

interface FakeBreachItem {
  readonly parentFolderId?: string;
  /** Its own level; 0 when absent. */
  readonly level?: number;
  readonly createdAtUtc?: string;
  readonly changedAtUtc?: string;
}

export interface FakeBreachFolder extends FakeBreachItem {
  readonly folderId: string;
  readonly name: string;
}

export interface FakeBreachFile extends FakeBreachItem {
  readonly fileId: string;
  readonly title: string;
  readonly body: string;
}

/** The folders and files of a fake Storage. A story or test may change the lists while the page is shown. */
export interface FakeBreachTree {
  readonly folders?: readonly FakeBreachFolder[];
  readonly files?: readonly FakeBreachFile[];
}

const newYear = '2027-01-01T10:00:00Z';

/**
 * The files of one open Storage of the fake breached network, by the gate rule of SPEC-37: an item with a higher level
 * than what holds it is locked until it is hacked.
 */
export class FakeBreachFiles {
  private readonly hackedIds = new Set<string>();
  private readonly decodedIds = new Set<string>();

  constructor(
    private readonly href: string,
    private readonly storageLevel: number,
    private readonly tree: FakeBreachTree,
    private readonly showsLevels: boolean,
  ) {}

  /** A challenge on a folder or file was won. */
  hack(itemId: string): void {
    this.hackedIds.add(itemId);
  }

  isReadable(fileId: string): boolean {
    const file = this.files.find((known) => known.fileId === fileId);
    return file !== undefined && this.isSeen(file) && !this.isLocked(file.fileId, file);
  }

  list(): Response {
    return sirenResponse({
      class: ['breach-files', 'collection'],
      entities: [
        ...this.folders
          .filter((folder) => this.isSeen(folder))
          .map((folder) => ({
            rel: ['urn:scifilarnetwork:rels:breach-folder'],
            class: ['breach-folder'],
            properties: {
              folderId: folder.folderId,
              name: folder.name,
              ...this.placed(folder.folderId, folder),
            },
          })),
        ...this.files
          .filter((file) => this.isSeen(file))
          .map((file) => ({
            rel: ['urn:scifilarnetwork:rels:breach-file'],
            class: ['breach-file'],
            properties: {
              fileId: file.fileId,
              title: file.title,
              ...this.placed(file.fileId, file),
            },
            ...(this.isLocked(file.fileId, file)
              ? {}
              : { actions: [post('open-file', `${this.href}/${file.fileId}/open`)] }),
          })),
      ],
      links: [{ rel: ['self'], href: this.href }],
    });
  }

  /** @param request What is asked of the file, such as `open`. */
  answerFile(fileId: string, request: string): Response {
    const file = this.files.find((known) => known.fileId === fileId);
    if (file === undefined || !this.isSeen(file)) {
      return errorResponse(404, 'errors.breachFileGone');
    }
    if (this.isLocked(fileId, file)) {
      return errorResponse(403, 'errors.breachFileLocked');
    }
    if (request === 'decoding') {
      this.decodedIds.add(fileId);
      return new Response(null, { status: 204 });
    }
    const isDecodingDue = this.levelOf(file) > 0 && !this.decodedIds.has(fileId);
    return sirenResponse({
      class: ['breach-file'],
      properties: { fileId, title: file.title, bodyBlocks: fakeBody(file.body) },
      links: [
        { rel: [breachFilesRelation], href: this.href },
        { rel: [breachRelation], href: breachPath },
        { rel: [mediaContentRelation], href: mediaContentPath },
      ],
      actions: [
        post('copy-to-datapad', `${breachPath}/copies`),
        ...(isDecodingDue ? [post('mark-decoded', `${this.href}/${fileId}/decoding`)] : []),
      ],
    });
  }

  private get folders(): readonly FakeBreachFolder[] {
    return this.tree.folders ?? [];
  }

  private get files(): readonly FakeBreachFile[] {
    return this.tree.files ?? [];
  }

  private holderOf({ parentFolderId }: FakeBreachItem): FakeBreachFolder | undefined {
    return this.folders.find(({ folderId }) => folderId === parentFolderId);
  }

  /** The highest level on the way to the item, its own included. */
  private levelOf(item: FakeBreachItem): number {
    return Math.max(item.level ?? 0, this.levelAround(item));
  }

  private levelAround(item: FakeBreachItem): number {
    const holder = this.holderOf(item);
    return holder === undefined ? this.storageLevel : this.levelOf(holder);
  }

  private isLocked(itemId: string, item: FakeBreachItem): boolean {
    return (item.level ?? 0) > this.levelAround(item) && !this.hackedIds.has(itemId);
  }

  /** Whether everything that holds the item is open. */
  private isSeen(item: FakeBreachItem): boolean {
    const holder = this.holderOf(item);
    return holder === undefined || (this.isSeen(holder) && !this.isLocked(holder.folderId, holder));
  }

  private placed(itemId: string, item: FakeBreachItem) {
    const isLocked = this.isLocked(itemId, item);
    return {
      parentFolderId: item.parentFolderId,
      isLocked,
      ...(isLocked && this.showsLevels ? { level: item.level } : {}),
      createdAtUtc: item.createdAtUtc ?? newYear,
      changedAtUtc: item.changedAtUtc ?? item.createdAtUtc ?? newYear,
    };
  }
}

function post(name: string, href: string) {
  return { name, href, method: 'POST', type: 'application/json', title: name };
}
