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
import { storageMediaAddress } from '../storage/storage';
import { StorageCopyNotice, useStorageCopies } from '../storage/storageCopies';
import { loadDatapadFile, type DatapadFile } from './datapads';

/** One file of an opened datapad, in a panel in front of the tree. */
export function DatapadFileView({
  href,
  requests,
  isHandled,
  onClose,
}: {
  readonly href: string;
  readonly requests: ClientRequests;
  readonly isHandled: (code: string) => boolean;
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
          isHandled={isHandled}
          onClose={onClose}
        />
      )}
    </div>
  );
}

function FileDetails({
  file,
  requests,
  isHandled,
  onClose,
}: {
  readonly file: DatapadFile;
  readonly requests: ClientRequests;
  readonly isHandled: (code: string) => boolean;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  const copies = useStorageCopies(requests, isHandled);
  return (
    <TitledPanel title={file.title} className="storage-panel">
      <section className="storage-file-body" aria-label={t('storage.body')}>
        <ContentDisplay
          blocks={file.bodyBlocks}
          mediaAddress={storageMediaAddress(file.mediaContent)}
        />
      </section>
      <StorageCopyNotice copies={copies} />
      <div className="form-buttons">
        <HudButton
          variant="main"
          disabled={copies.saving}
          // The file, not its address: opened again with the code, it is still the same copy to make.
          onClick={() => void copies.save(file.save, file.fileId)}
        >
          {t('storage.saveToStorage')}
        </HudButton>
        <HudButton onClick={onClose}>{t('common.close')}</HudButton>
        {copies.saving && <LoadingSign />}
      </div>
    </TitledPanel>
  );
}
