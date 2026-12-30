import { useEffect, useState, type ReactNode } from 'react';
import type { SirenAction } from '../api/siren';
import { ContentDisplay } from '../content/ContentDisplay';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine, LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';
import { storageMediaAddress } from '../storage/storage';
import { openBreachFile, type OpenBreachFile } from './breachFiles';
import { DatapadCopyNotice, useDatapadCopies } from './datapadCopies';
import { useBreachLoad } from './useBreachLoad';

interface FileViewProps {
  /** The datapad that takes the copies; `null` until one is chosen. */
  readonly datapadName: string | null;
  readonly isLostAccess: (code: string) => boolean;
  /** The file is no longer open to the hacker, so the Storage is read again. */
  readonly onGone: () => void;
  /** Leads back to the tree. */
  readonly back: ReactNode;
}

/** One open file of a breached Storage. */
export function BreachFileView({ open, ...view }: FileViewProps & { readonly open: SirenAction }) {
  const client = useDeviceApiClient();
  const [attempt, setAttempt] = useState(0);
  const load = useBreachLoad(() => openBreachFile(client, open), attempt, view.isLostAccess);

  if (load.state === 'loading') {
    return <LoadingLine />;
  }
  return load.state === 'failed' ? (
    <LoadFailure code={load.code} onRetry={() => setAttempt((count) => count + 1)}>
      {view.back}
    </LoadFailure>
  ) : (
    <FileDetails file={load.value} {...view} />
  );
}

function FileDetails({
  file,
  datapadName,
  isLostAccess,
  onGone,
  back,
}: FileViewProps & { readonly file: OpenBreachFile }) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const copies = useDatapadCopies(
    { kind: 'personalFile', id: file.fileId },
    file.copyToDatapad,
    datapadName,
    isLostAccess,
    onGone,
  );
  const { markDecoded } = file;

  useEffect(() => {
    if (markDecoded !== null) {
      // Without an answer the text only decodes once more, the next time it is read.
      client.submitAction(markDecoded, {}).catch(() => undefined);
    }
  }, [client, markDecoded]);

  return (
    <TitledPanel title={file.title} className="network-panel">
      <section className="storage-file-body" aria-label={t('storage.body')}>
        <ContentDisplay
          blocks={file.bodyBlocks}
          mediaAddress={storageMediaAddress(file.mediaContent)}
          isDecoding={markDecoded !== null}
        />
      </section>
      <DatapadCopyNotice copies={copies} />
      {datapadName === null && <p>{t('breach.chooseDatapadFirst')}</p>}
      <div className="form-buttons">
        <HudButton
          variant="main"
          disabled={copies.copying || datapadName === null}
          onClick={() => void copies.copy()}
        >
          {t('breach.copyToDatapad')}
        </HudButton>
        {back}
        {copies.copying && <LoadingSign />}
      </div>
    </TitledPanel>
  );
}
