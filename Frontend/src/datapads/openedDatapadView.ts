import type { TreeSort } from '../content/contentTree';
import { useSessionState, type SetSessionState } from '../signedIn/sessionMemory';

/** The opened datapad and how the player left its tree. */
export interface OpenedDatapadView {
  readonly href: string;
  readonly sort: TreeSort;
  readonly openFolderIds: ReadonlySet<string>;
  /** A file to open as soon as the datapad is shown, once. */
  readonly fileIdToRead?: string;
}

/** A datapad just opened: sorted by name, with every folder closed (MANAGER-08). */
export function firstView(href: string): OpenedDatapadView {
  return { href, sort: 'name', openFolderIds: new Set() };
}

/**
 * The datapad open on the Datapads screen; `null` for none. It stays open for the session, so the player finds it again
 * after visiting another page, and another page can open one there.
 */
export function useDatapadBeingRead(): [
  OpenedDatapadView | null,
  SetSessionState<OpenedDatapadView | null>,
] {
  return useSessionState<OpenedDatapadView | null>('datapads.opened', () => null);
}
