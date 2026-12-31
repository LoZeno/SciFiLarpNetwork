import type { ApiClient } from '../api/client';
import {
  breachFilesRelation,
  breachInboxRelation,
  breachSentRelation,
  type SirenAction,
  type SirenEntity,
} from '../api/siren';
import { linkHref } from '../device/deviceApi';
import type { ListPage } from '../hud/ListPaging';
import { unreadable } from '../identification/cardIdentification';
import type { MailboxView } from '../mailbox/mailbox';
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
  /** Where the messages of each view are listed; only of an open inbox read by itself. */
  readonly messageHrefs: Readonly<Record<MailboxView, string>> | null;
}

export interface BreachNodePage extends ListPage {
  readonly nodes: readonly BreachNode[];
}

/** Where the hacker is among the news and the nodes. The page's address keeps it, so a reload opens the same place. */
export interface NodePlace {
  readonly search: string;
  readonly pageNumber: number;
  /** The story that is read; `null` for the lists, and while a node is open. */
  readonly storyId: string | null;
  /** The hacker is planting a story (SPEC-56); never while a story is read or a node is open. */
  readonly isPlanting: boolean;
  /** The open node; `null` for the list. */
  readonly nodeId: string | null;
  /** Which messages of an open inbox are shown. */
  readonly view: MailboxView;
  readonly messagePage: number;
  /** The message that is read in the open inbox, by its place there; `null` for the list. */
  readonly messageId: string | null;
  /** The file that is read in the open Storage; `null` for its tree. */
  readonly fileId: string | null;
}

export type GoToNodePlace = (place: NodePlace, options?: { readonly replace: boolean }) => void;

export function isBreachNodeKind(kind: unknown): kind is BreachNodeKind {
  return kind === 'inbox' || kind === 'storage';
}

export function readNodePlace(search: URLSearchParams): NodePlace {
  return {
    search: search.get('search') ?? '',
    pageNumber: pageIn(search, 'page'),
    storyId: search.has('node') ? null : search.get('story'),
    isPlanting: search.has('plant') && !search.has('node') && !search.has('story'),
    nodeId: search.get('node'),
    view: search.get('view') === 'sent' ? 'sent' : 'inbox',
    messagePage: pageIn(search, 'messages'),
    messageId: search.get('message'),
    fileId: search.get('file'),
  };
}

/** The open node as the hacker first finds it, or the list for `null`, on the same page of the list. */
export function placeAtNode({ search, pageNumber }: NodePlace, nodeId: string | null): NodePlace {
  return {
    search,
    pageNumber,
    storyId: null,
    isPlanting: false,
    nodeId,
    view: 'inbox',
    messagePage: 1,
    messageId: null,
    fileId: null,
  };
}

/** The address, after the page's own path, of a place among the news and the nodes. */
export function nodeSearch(place: NodePlace): string {
  const { search, pageNumber, storyId, isPlanting, nodeId, view, messagePage, messageId, fileId } =
    place;
  const parameters = new URLSearchParams(listParameters(search, pageNumber));
  if (nodeId !== null) {
    parameters.set('node', nodeId);
    if (view === 'sent') {
      parameters.set('view', view);
    }
    if (messagePage > 1) {
      parameters.set('messages', String(messagePage));
    }
    if (messageId !== null) {
      parameters.set('message', messageId);
    }
    if (fileId !== null) {
      parameters.set('file', fileId);
    }
  }
  if (storyId !== null) {
    parameters.set('story', storyId);
  }
  if (isPlanting) {
    parameters.set('plant', '1');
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
  return readNode(await client.getResource(nodeHref(nodesHref, nodeId)));
}

export function nodeHref(nodesHref: string, nodeId: string): string {
  return `${nodesHref}/${encodeURIComponent(nodeId)}`;
}

/** Opens a node without protection; opening it twice does no harm. */
export async function openNode(client: ApiClient, action: SirenAction): Promise<void> {
  await client.submitAction(action, {}, { mayGiveUp: true });
}

function pageIn(search: URLSearchParams, parameter: string): number {
  const page = Number(search.get(parameter));
  return Number.isInteger(page) && page > 0 ? page : 1;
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
  const inbox = linkHref(entity, breachInboxRelation);
  const sent = linkHref(entity, breachSentRelation);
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
    messageHrefs: inbox === null || sent === null ? null : { inbox, sent },
  };
}
