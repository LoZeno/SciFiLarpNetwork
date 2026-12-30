import type { ApiClient } from '../api/client';
import { breachFilesRelation, type SirenAction, type SirenEntity } from '../api/siren';
import { linkHref } from '../device/deviceApi';
import type { ListPage } from '../hud/ListPaging';
import { unreadable } from '../identification/cardIdentification';
import { findAction } from '../networks/characterSession';

/** What a node is, as the server names it, also as the target of a challenge (CROSSCUT-03). */
export type BreachNodeKind = 'inbox' | 'storage';

/** An inbox or a Storage of the breached network, with no more than the hacker may know (WEBFORM-16). */
export interface BreachNode {
  readonly nodeId: string;
  readonly kind: BreachNodeKind;
  /** The address, with the Storage's own identifier when its character has no open inbox there. */
  readonly label: string;
  /** Whether it opens with a challenge only. */
  readonly isProtected: boolean;
  /** Whether the hacker has opened it in this breach. */
  readonly isOpen: boolean;
  /** Its level, only while the game shows levels to hackers (SPEC-26). */
  readonly protectionLevel: number | null;
  /** The wait before the next try; `null` for none. */
  readonly cooldownSeconds: number | null;
  /** Opens it at once; `null` when that takes a challenge, or when it is open. */
  readonly open: SirenAction | null;
  /** Where its folders and files are listed; only of an open Storage read by itself. */
  readonly filesHref: string | null;
}

export interface BreachNodePage extends ListPage {
  readonly nodes: readonly BreachNode[];
}

/** Which messages of an open inbox are shown. */
export type InboxView = 'received' | 'sent';

/** Where the hacker is among the nodes. The page's address keeps it, so a reload opens the same place. */
export interface NodePlace {
  readonly search: string;
  readonly pageNumber: number;
  /** The open node; `null` for the list. */
  readonly nodeId: string | null;
  readonly view: InboxView;
  /** The file that is read in the open Storage; `null` for its tree. */
  readonly fileId: string | null;
}

export type GoToNodePlace = (place: NodePlace, options?: { readonly replace: boolean }) => void;

export function isBreachNodeKind(kind: unknown): kind is BreachNodeKind {
  return kind === 'inbox' || kind === 'storage';
}

export function readNodePlace(search: URLSearchParams): NodePlace {
  const page = Number(search.get('page'));
  return {
    search: search.get('search') ?? '',
    pageNumber: Number.isInteger(page) && page > 0 ? page : 1,
    nodeId: search.get('node'),
    view: search.get('view') === 'sent' ? 'sent' : 'received',
    fileId: search.get('file'),
  };
}

/** The address, after the page's own path, of a place among the nodes. */
export function nodeSearch({ search, pageNumber, nodeId, view, fileId }: NodePlace): string {
  const parameters = new URLSearchParams(listParameters(search, pageNumber));
  if (nodeId !== null) {
    parameters.set('node', nodeId);
    if (view === 'sent') {
      parameters.set('view', view);
    }
    if (fileId !== null) {
      parameters.set('file', fileId);
    }
  }
  return `?${parameters.toString()}`;
}

export async function loadNodePage(
  client: ApiClient,
  href: string,
  { search, pageNumber }: Pick<NodePlace, 'search' | 'pageNumber'>,
): Promise<BreachNodePage> {
  const parameters = new URLSearchParams(listParameters(search, pageNumber));
  const entity = await client.getResource(`${href}?${parameters.toString()}`);
  const { pageNumber: shown, pageCount } = entity.properties ?? {};
  if (typeof shown !== 'number' || typeof pageCount !== 'number') {
    throw unreadable();
  }
  return {
    pageNumber: shown,
    pageCount,
    nodes: (entity.entities ?? []).map(readNode),
    hasPrevious: linkHref(entity, 'prev') !== null,
    hasNext: linkHref(entity, 'next') !== null,
  };
}

/** @throws ApiError when the node is not open in this breach. */
export async function loadOpenNode(
  client: ApiClient,
  nodesHref: string,
  nodeId: string,
): Promise<BreachNode> {
  return readNode(await client.getResource(`${nodesHref}/${encodeURIComponent(nodeId)}`));
}

/** Opens a node without protection; opening it twice does no harm. */
export async function openNode(client: ApiClient, action: SirenAction): Promise<void> {
  await client.submitAction(action, {}, { mayGiveUp: true });
}

function listParameters(search: string, pageNumber: number): Record<string, string> {
  return { page: String(pageNumber), ...(search === '' ? {} : { search }) };
}

function readNode(entity: SirenEntity): BreachNode {
  const { nodeId, kind, label, isProtected, isOpen, protectionLevel, cooldownSeconds } =
    entity.properties ?? {};
  if (typeof nodeId !== 'string' || !isBreachNodeKind(kind) || typeof label !== 'string') {
    throw unreadable();
  }
  return {
    nodeId,
    kind,
    label,
    isProtected: isProtected === true,
    isOpen: isOpen === true,
    protectionLevel: typeof protectionLevel === 'number' ? protectionLevel : null,
    cooldownSeconds: typeof cooldownSeconds === 'number' ? cooldownSeconds : null,
    open: findAction(entity, 'open-node'),
    filesHref: linkHref(entity, breachFilesRelation),
  };
}
