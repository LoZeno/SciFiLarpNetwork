import { useEffect, useMemo, useRef, useState } from 'react';
import type { ApiClient } from '../api/client';
import { ClientRequests } from '../api/clientRequests';
import { storageRelation, type SirenAction } from '../api/siren';
import { useLoad, type Load } from '../api/useLoad';
import { withFolderToggled, type TreeSort } from '../content/contentTree';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { NodeProtection } from '../encryption/NodeProtection';
import { LoadingLine } from '../hud/Crt';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { useLiveSignal } from '../liveUpdates/LiveSignals';
import { LoadFailure } from '../networks/PlayerShell';
import { FrontLayer } from '../signedIn/FrontLayer';
import { useSignedInCharacter } from '../signedIn/signedInCharacter';
import { useLeave } from '../signedIn/unsavedText';
import { useLostAccess } from '../signedIn/useLostAccess';
import { closeStorageRequest, loadStorage, previewBody, type Storage } from './storage';
import { alreadyRemoved, type StorageItemKind } from './storageCommands';
import { destinations, foldersAbove } from './storageTree';
import { StorageFileView } from './StorageFileView';
import { StorageFolderView } from './StorageFolderView';
import { StorageItemForm } from './StorageItemForm';
import { StorageTreePanel } from './StorageTreePanel';

/**
 * The signed-in character's personal files: their Storage on the signed-in network (WEBFORM-08). The sort and the open
 * folders last while the page is open.
 */
export function StoragePage() {
  const { t } = useLocale();
  const character = useSignedInCharacter();
  const href = character.links.find((link) => link.rel.includes(storageRelation))?.href;
  const opened = useRef(href);
  opened.current ??= href;
  return opened.current === undefined ? (
    <StatusMessage kind="error">
      <p>{t('errors.notFound')}</p>
    </StatusMessage>
  ) : (
    <OpenStorage href={opened.current} networkCode={character.networkCode} />
  );
}

/** What is open in front of the tree. */
type Front =
  | {
      readonly show: 'file';
      readonly href: string;
      /** Where a new file was to go; one that an encrypted folder did not take is at the top. */
      readonly intendedFolderId?: string | null;
    }
  | { readonly show: 'folder'; readonly folderId: string }
  | {
      readonly show: 'new';
      readonly item: StorageItemKind;
      readonly subject: string;
      readonly parentFolderId: string | null;
    };

/** The close action of the last tree read, kept so that a lost answer can be settled while the tree loads again. */
function useStorageRequests(client: ApiClient, load: Load<Storage>): ClientRequests {
  const close = useRef<SirenAction | null>(null);
  if (load.state === 'loaded') {
    close.current = load.value.close;
  }
  return useMemo(
    () =>
      new ClientRequests(
        (action, values) => client.submitAction(action, values, { mayGiveUp: true }),
        (kind, requestId) => closeStorageRequest(client, close.current!, kind, requestId),
      ),
    [client],
  );
}

/** The tree, which can be read again in view or, when what it shows is known to be wrong, out of view. */
function useStorageTree(client: ApiClient, href: string) {
  const [read, setRead] = useState({ attempt: 0, inView: false });
  const load = useLoad(() => loadStorage(client, href), read.attempt);
  const last = useRef<Storage | null>(null);
  if (load.state === 'loaded') {
    last.current = load.value;
  }
  const readAgain = (inView: boolean) =>
    setRead(({ attempt }) => ({ attempt: attempt + 1, inView }));
  return {
    load,
    last: last.current,
    shown: load.state !== 'loaded' && !read.inView ? null : last.current,
    refresh: () => readAgain(true),
    reload: () => readAgain(false),
  };
}

function OpenStorage({
  href,
  networkCode,
}: {
  readonly href: string;
  readonly networkCode: string;
}) {
  const { t, locale } = useLocale();
  const client = useDeviceApiClient();
  const isLostAccess = useLostAccess(networkCode);
  const leave = useLeave();
  const [front, setFront] = useState<Front | null>(null);
  const [removed, setRemoved] = useState(false);
  const [sort, setSort] = useState<TreeSort>('name');
  const [openFolderIds, setOpenFolderIds] = useState<ReadonlySet<string>>(new Set());
  const { load, last, shown, refresh, reload } = useStorageTree(client, href);
  const requests = useStorageRequests(client, load);
  useLiveSignal('storage', refresh);
  const drafts = useRef(0);
  const openings = useRef(0);
  const failedCode = load.state === 'failed' ? load.code : null;
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;

  useEffect(() => {
    if (failedCode !== null) {
      isLostAccessRef.current(failedCode);
    }
  }, [failedCode]);

  const openFolderId = front?.show === 'folder' ? front.folderId : null;
  const isOpenFolderGone =
    openFolderId !== null &&
    last !== null &&
    !last.folders.some(({ folderId }) => folderId === openFolderId);
  useEffect(() => {
    if (isOpenFolderGone) {
      setFront(null);
      setRemoved(true);
    }
  }, [isOpenFolderGone]);

  function openInFront(next: Front) {
    openings.current += 1;
    setRemoved(false);
    setFront(next);
  }

  function closeFront() {
    setFront(null);
    refresh();
  }

  function showRemoved() {
    setFront(null);
    setRemoved(true);
    reload();
  }

  /** Opens the folders above a saved item, so the player sees where it went. */
  function reveal(storage: Storage, parentFolderId: string | null) {
    setOpenFolderIds(
      (open) => new Set([...open, ...foldersAbove(storage.folders, parentFolderId)]),
    );
  }

  function addNew(item: StorageItemKind) {
    drafts.current += 1;
    openInFront({ show: 'new', item, subject: `draft-${drafts.current}`, parentFolderId: null });
  }

  function renderFront(storage: Storage, opened: Front) {
    const topName = t('storage.top');
    const shared = { requests, isLostAccess };
    const levels = { storage, readStorage: () => loadStorage(client, href) };
    switch (opened.show) {
      case 'file':
        return (
          <StorageFileView
            {...shared}
            {...levels}
            key={openings.current}
            href={opened.href}
            intendedFolderId={opened.intendedFolderId ?? null}
            destinations={destinations(storage.folders, topName, locale)}
            requestPreview={(fileId) => (body) =>
              previewBody(client, storage.preview, fileId, body)
            }
            onChanged={refresh}
            onRemoved={showRemoved}
            onClose={closeFront}
          />
        );
      case 'folder': {
        const folder = storage.folders.find(({ folderId }) => folderId === opened.folderId);
        return folder === undefined ? null : (
          <StorageFolderView
            {...shared}
            {...levels}
            key={openings.current}
            folder={folder}
            destinations={destinations(storage.folders, topName, locale, folder.folderId)}
            requestPreview={(body) => previewBody(client, storage.preview, null, body)}
            onChanged={refresh}
            onRemoved={showRemoved}
            onReload={refresh}
            onClose={closeFront}
          />
        );
      }
      case 'new':
        return (
          <StorageItemForm
            {...shared}
            key={openings.current}
            target={{
              state: 'new',
              item: opened.item,
              subject: opened.subject,
              add: opened.item === 'file' ? storage.addFile : storage.addFolder,
              parentFolderId: opened.parentFolderId,
            }}
            destinations={destinations(storage.folders, topName, locale)}
            requestPreview={(body) => previewBody(client, storage.preview, null, body)}
            onSaved={(saved, parentFolderId) => {
              if (saved === alreadyRemoved) {
                showRemoved();
                return;
              }
              reveal(storage, parentFolderId);
              if (opened.item === 'file') {
                openInFront({ show: 'file', href: saved.href, intendedFolderId: parentFolderId });
                refresh();
              } else {
                closeFront();
              }
            }}
            onCancel={(hasTriedToSave) => (hasTriedToSave ? closeFront() : setFront(null))}
            onReload={(item) =>
              item.item === 'file'
                ? openInFront({ show: 'file', href: item.actions.change.href })
                : closeFront()
            }
          />
        );
    }
  }

  return (
    <>
      {load.state === 'failed' && <LoadFailure code={load.code} onRetry={reload} />}
      {load.state !== 'failed' && shown === null && <LoadingLine />}
      {shown !== null && (
        <StorageTreePanel
          storage={shown}
          protection={
            <NodeProtection
              node={{
                kind: 'storage',
                level: shown.protectionLevel,
                requestEncryption: shown.requestEncryption,
                encrypt: shown.encrypt,
              }}
              requests={requests}
              isLostAccess={isLostAccess}
              onChanged={refresh}
            />
          }
          sort={sort}
          openFolderIds={openFolderIds}
          removed={removed}
          onRemovedClosed={() => setRemoved(false)}
          onSort={setSort}
          onToggle={({ folderId }) => setOpenFolderIds((open) => withFolderToggled(open, folderId))}
          onOpenFolder={({ folderId }) => openInFront({ show: 'folder', folderId })}
          onOpenFile={(file) => openInFront({ show: 'file', href: file.href })}
          onAddFolder={() => addNew('folder')}
          onAddFile={() => addNew('file')}
        />
      )}
      <FrontLayer
        open={front !== null}
        label={t(
          front?.show === 'new'
            ? front.item === 'file'
              ? 'storage.addFile'
              : 'storage.addFolder'
            : 'storage.title',
        )}
        onDismiss={() => leave(closeFront)}
      >
        {front !== null && last !== null && renderFront(last, front)}
      </FrontLayer>
    </>
  );
}
