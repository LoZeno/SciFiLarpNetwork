import { useEffect, useRef, useState } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import type { SirenAction } from '../api/siren';
import { useLoad } from '../api/useLoad';
import { withFolderToggled } from '../content/contentTree';
import { ContentTreeView } from '../content/ContentTreeView';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { SuccessNotice } from '../hud/SuccessNotice';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';
import { FrontLayer } from '../signedIn/FrontLayer';
import { useDeletionRequests, type DeletableItem } from './datapadDeletion';
import { DatapadFileView } from './DatapadFileView';
import { DatapadItemDeletion } from './DatapadItemDeletion';
import { loadOpenedDatapad, type DatapadFolder, type OpenedDatapad } from './datapads';
import type { OpenedDatapadView } from './openedDatapadView';
import { ReadOnlyMark } from './ReadOnlyMark';

/**
 * An opened datapad: its folders and files as a tree, or only its name when it is protected. A file opens in front of
 * the tree, which is read again when the file is closed and keeps its open folders and its sort. On a read-write datapad
 * the player can delete what is open to them (SPEC-66).
 * @param answered The datapad as the server sent it when it was opened, so it is not read twice.
 * @param isHandled Takes over an error that ends the opening or the session.
 */
export function OpenedDatapadPanel({
  view,
  answered,
  requests,
  isHandled,
  onView,
  onClose,
}: {
  readonly view: OpenedDatapadView;
  readonly answered: OpenedDatapad | null;
  readonly requests: ClientRequests;
  readonly isHandled: (code: string) => boolean;
  readonly onView: (change: (view: OpenedDatapadView) => OpenedDatapadView) => void;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [attempt, setAttempt] = useState(0);
  const [file, setFile] = useState<{ readonly href: string; readonly opening: number } | null>(
    null,
  );
  const openings = useRef(0);
  const load = useLoad(
    () =>
      attempt === 0 && answered !== null
        ? Promise.resolve(answered)
        : loadOpenedDatapad(client, view.href),
    attempt,
  );
  const last = useRef(answered);
  if (load.state === 'loaded') {
    last.current = load.value;
  }
  const deletions = useDeletionRequests(client, last.current?.closeRequest ?? null);
  /** The folder the player is asked about, kept while the question closes. */
  const [folder, setFolder] = useState<DeletableItem | null>(null);
  const [isAsking, setIsAsking] = useState(false);
  /** Counts the questions, so each one starts without the last one's failure. */
  const [question, setQuestion] = useState(0);
  const [deletedCount, setDeletedCount] = useState(0);
  const [isNoticeOpen, setIsNoticeOpen] = useState(false);
  const failedCode = load.state === 'failed' ? load.code : null;
  const isHandledRef = useRef(isHandled);
  isHandledRef.current = isHandled;

  useEffect(() => {
    if (failedCode !== null) {
      isHandledRef.current(failedCode);
    }
  }, [failedCode]);

  const readAgain = () => setAttempt((count) => count + 1);

  function openFile(href: string | null) {
    if (href !== null) {
      openings.current += 1;
      setFile({ href, opening: openings.current });
    }
  }

  const { fileIdToRead } = view;
  const readFirst = useRef((_fileId: string) => undefined as void);
  readFirst.current = (fileId) => {
    onView(({ fileIdToRead: _read, ...rest }) => rest);
    openFile(last.current?.files.find((known) => known.fileId === fileId)?.href ?? null);
  };

  useEffect(() => {
    if (load.state === 'loaded' && fileIdToRead !== undefined) {
      readFirst.current(fileIdToRead);
    }
  }, [load.state, fileIdToRead]);

  function closeFile() {
    setFile(null);
    readAgain();
  }

  function askToDelete({ folderId, name, version }: DatapadFolder, remove: SirenAction) {
    setFolder({ itemId: folderId, name, version, remove });
    setQuestion((count) => count + 1);
    setIsAsking(true);
  }

  function stopAsking() {
    setIsAsking(false);
    readAgain();
  }

  function onDeleted() {
    setDeletedCount((count) => count + 1);
    setIsNoticeOpen(true);
  }

  const datapad = last.current;
  return (
    <>
      {load.state === 'failed' && (
        <LoadFailure code={load.code} onRetry={readAgain}>
          <HudButton onClick={onClose}>{t('datapadReader.openAnother')}</HudButton>
        </LoadFailure>
      )}
      {load.state === 'loading' && datapad === null && <LoadingLine />}
      {load.state !== 'failed' && datapad !== null && (
        <TitledPanel title={datapad.name} className="storage-panel list-panel">
          <ReadOnlyMark datapad={datapad} />
          {isNoticeOpen && (
            <SuccessNotice key={deletedCount} onClose={() => setIsNoticeOpen(false)}>
              <p>{t('datapadReader.deleted')}</p>
            </SuccessNotice>
          )}
          {datapad.isProtected ? (
            <StatusMessage kind="warning">
              <p>{t('datapadReader.protected')}</p>
            </StatusMessage>
          ) : datapad.folders.length + datapad.files.length === 0 ? (
            <p role="status">{t('datapadReader.empty')}</p>
          ) : (
            <ContentTreeView
              label={datapad.name}
              folders={datapad.folders}
              files={datapad.files}
              sorts={['name', 'created']}
              sort={view.sort}
              openFolderIds={view.openFolderIds}
              onSort={(sort) => onView((current) => ({ ...current, sort }))}
              onToggle={({ folderId }) =>
                onView((current) => ({
                  ...current,
                  openFolderIds: withFolderToggled(current.openFolderIds, folderId),
                }))
              }
              onOpenFile={({ href }) => openFile(href)}
              renderFolderActions={(shown) => {
                const { remove } = shown;
                return remove === null ? null : (
                  <HudButton
                    aria-label={t('datapadReader.deleteItem').replace('{0}', () => shown.name)}
                    onClick={() => askToDelete(shown, remove)}
                  >
                    {t('datapadReader.delete')}
                  </HudButton>
                );
              }}
            />
          )}
          <div className="list-panel-actions">
            <HudButton onClick={onClose}>{t('datapadReader.openAnother')}</HudButton>
          </div>
        </TitledPanel>
      )}
      <FrontLayer open={file !== null} label={t('datapads.datapads')} onDismiss={closeFile}>
        {file !== null && (
          <DatapadFileView
            key={file.opening}
            href={file.href}
            requests={requests}
            deletions={deletions}
            isHandled={isHandled}
            onDeleted={() => {
              onDeleted();
              closeFile();
            }}
            onClose={closeFile}
          />
        )}
      </FrontLayer>
      {folder !== null && (
        <DatapadItemDeletion
          key={question}
          open={isAsking}
          item={folder}
          requests={deletions}
          isHandled={isHandled}
          onDeleted={() => {
            onDeleted();
            stopAsking();
          }}
          onReload={stopAsking}
          onCancel={() => setIsAsking(false)}
        />
      )}
    </>
  );
}
