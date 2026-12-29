import { useEffect, useRef, useState } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import { useLoad } from '../api/useLoad';
import { ContentDisplay } from '../content/ContentDisplay';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine, LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';
import { useLessProtectedCopy } from '../storage/lessProtectedCopy';
import { LessProtectedCopyQuestion } from '../storage/LessProtectedCopyQuestion';
import { storageMediaAddress } from '../storage/storage';
import { StorageCopyNotice, useStorageCopies } from '../storage/storageCopies';
import { DatapadItemDeletion } from './DatapadItemDeletion';
import { loadDatapadFile, type DatapadFile } from './datapads';

/** One file of an opened datapad, in a panel in front of the tree. */
export function DatapadFileView({
  href,
  requests,
  deletions,
  isHandled,
  onDeleted,
  onClose,
}: {
  readonly href: string;
  readonly requests: ClientRequests;
  readonly deletions: ClientRequests;
  readonly isHandled: (code: string) => boolean;
  readonly onDeleted: () => void;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [attempt, setAttempt] = useState(0);
  const load = useLoad(() => loadDatapadFile(client, href), attempt);
  const failedCode = load.state === 'failed' ? load.code : null;
  const isHandledRef = useRef(isHandled);
  isHandledRef.current = isHandled;

  useEffect(() => {
    if (failedCode !== null) {
      isHandledRef.current(failedCode);
    }
  }, [failedCode]);

  return (
    <div className="front-panel">
      {load.state === 'failed' && (
        <LoadFailure code={load.code} onRetry={() => setAttempt((count) => count + 1)}>
          <HudButton onClick={onClose}>{t('common.close')}</HudButton>
        </LoadFailure>
      )}
      {load.state === 'loading' && <LoadingLine />}
      {load.state === 'loaded' && (
        <FileDetails
          file={load.value}
          requests={requests}
          deletions={deletions}
          isHandled={isHandled}
          onDeleted={onDeleted}
          onClose={onClose}
        />
      )}
    </div>
  );
}

function FileDetails({
  file,
  requests,
  deletions,
  isHandled,
  onDeleted,
  onClose,
}: {
  readonly file: DatapadFile;
  readonly requests: ClientRequests;
  readonly deletions: ClientRequests;
  readonly isHandled: (code: string) => boolean;
  readonly onDeleted: () => void;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const copies = useStorageCopies(requests, isHandled);
  const lessProtected = useLessProtectedCopy(client, file.href, file.lessProtectedCopy);
  const [askingToSave, setAskingToSave] = useState(false);
  const [askingToDelete, setAskingToDelete] = useState(false);
  // The file, not its address: opened again with the code, it is still the same copy to make.
  const save = () => void copies.save(file.save, file.fileId);
  const { markDecoded } = file;

  async function saveUnlessLessProtected() {
    const next = await copies.check(lessProtected);
    if (next === 'ask') {
      setAskingToSave(true);
    } else if (next === 'save') {
      save();
    }
  }

  useEffect(() => {
    if (markDecoded !== null) {
      // Without an answer the text only decodes once more, the next time it is read.
      client.submitAction(markDecoded, {}).catch(() => undefined);
    }
  }, [client, markDecoded]);

  return (
    <TitledPanel title={file.title} className="storage-panel">
      <section className="storage-file-body" aria-label={t('storage.body')}>
        <ContentDisplay
          blocks={file.bodyBlocks}
          mediaAddress={storageMediaAddress(file.mediaContent)}
          isDecoding={markDecoded !== null}
        />
      </section>
      <StorageCopyNotice copies={copies} />
      <div className="form-buttons">
        <HudButton
          variant="main"
          disabled={copies.saving}
          onClick={() => void saveUnlessLessProtected()}
        >
          {t('storage.saveToStorage')}
        </HudButton>
        {file.remove !== null && (
          <HudButton disabled={copies.saving} onClick={() => setAskingToDelete(true)}>
            {t('datapadReader.delete')}
          </HudButton>
        )}
        <HudButton onClick={onClose}>{t('common.close')}</HudButton>
        {copies.saving && <LoadingSign />}
      </div>
      <LessProtectedCopyQuestion
        open={askingToSave}
        copy={lessProtected.copy}
        onSave={() => {
          setAskingToSave(false);
          save();
        }}
        onCancel={() => setAskingToSave(false)}
      />
      {file.remove !== null && (
        <DatapadItemDeletion
          open={askingToDelete}
          item={{
            itemId: file.fileId,
            name: file.title,
            version: file.version,
            remove: file.remove,
          }}
          requests={deletions}
          isHandled={isHandled}
          onDeleted={onDeleted}
          onReload={onClose}
          onCancel={() => setAskingToDelete(false)}
        />
      )}
    </TitledPanel>
  );
}
