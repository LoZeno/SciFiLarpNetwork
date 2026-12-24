import { useEffect, useRef, useState } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import { useLoad } from '../api/useLoad';
import { withFolderToggled, type TreeSort } from '../content/contentTree';
import { ContentTreeView } from '../content/ContentTreeView';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';
import { FrontLayer } from '../signedIn/FrontLayer';
import { DatapadFileView } from './DatapadFileView';
import { loadOpenedDatapad, type OpenedDatapad } from './datapads';

/** The opened datapad and how the player left its tree. */
export interface OpenedDatapadView {
  readonly href: string;
  readonly sort: TreeSort;
  readonly openFolderIds: ReadonlySet<string>;
}

/** A datapad just opened: sorted by name, with every folder closed (MANAGER-08). */
export function firstView(href: string): OpenedDatapadView {
  return { href, sort: 'name', openFolderIds: new Set() };
}

/**
 * An opened datapad: its folders and files as a tree, or only its name when it is protected. A file opens in front of
 * the tree, which is read again when the file is closed and keeps its open folders and its sort.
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

  function closeFile() {
    setFile(null);
    readAgain();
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
            isHandled={isHandled}
            onClose={closeFile}
          />
        )}
      </FrontLayer>
    </>
  );
}
