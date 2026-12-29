import { useRef, useState } from 'react';
import type { SirenAction } from '../api/siren';
import { withFolderToggled } from '../content/contentTree';
import { ContentTreeView } from '../content/ContentTreeView';
import type { OpenedDatapadView } from '../datapads/openedDatapadView';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { HudButton } from '../hud/HudButton';
import { LockMark } from '../hud/LockMark';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { FrontLayer } from '../signedIn/FrontLayer';
import { ComputerDatapadSection } from './ComputerDatapadSection';
import {
  loadDatapadToEncrypt,
  openDatapadToEncrypt,
  type DatapadToEncrypt,
} from './datapadEncryption';
import { DatapadEncryptionPanel } from './DatapadEncryptionPanel';
import { useComputerDatapad } from './useComputerDatapad';

interface ChosenItem {
  readonly name: string;
  readonly levelsHref: string;
}

/** **Encrypt a datapad** on the Computer screen (SPEC-67). */
export function DatapadEncryptionSection({
  open,
  maximumCodeLength,
  changes,
  isLostAccess,
  onChanged,
}: {
  readonly open: SirenAction;
  readonly maximumCodeLength: number | undefined;
  readonly changes: number;
  readonly isLostAccess: (code: string) => boolean;
  /** Something was encrypted, or could not be because it had changed. */
  readonly onChanged: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [chosen, setChosen] = useState<ChosenItem | null>(null);
  const opened = useComputerDatapad<DatapadToEncrypt>({
    memoryKey: 'computer.datapadToEncrypt',
    changes,
    read: (href) => loadDatapadToEncrypt(client, href),
    isLostAccess,
  });
  const close = () => setChosen(null);
  // While the panel folds away it may be opened again, also for the same item, which must start afresh.
  const choices = useRef(0);
  function choose(item: ChosenItem) {
    choices.current += 1;
    setChosen(item);
  }
  return (
    <>
      <ComputerDatapadSection
        title={t('computer.encryptDatapad')}
        help={t('computer.encryptHelp')}
        opened={opened}
        maximumCodeLength={maximumCodeLength}
        request={(code) => openDatapadToEncrypt(client, open, code)}
        isLostAccess={isLostAccess}
      >
        {(datapad, view, setView) => (
          <EncryptableDatapad
            datapad={datapad}
            view={view}
            onView={(change) => setView((current) => (current === null ? null : change(current)))}
            onChoose={choose}
          />
        )}
      </ComputerDatapadSection>
      <FrontLayer
        open={chosen !== null}
        label={t('computer.encryptItem').replace('{0}', () => chosen?.name ?? '')}
        onDismiss={close}
      >
        {chosen !== null && (
          <DatapadEncryptionPanel
            key={choices.current}
            name={chosen.name}
            levelsHref={chosen.levelsHref}
            isLostAccess={isLostAccess}
            onChanged={onChanged}
            onClose={close}
          />
        )}
      </FrontLayer>
    </>
  );
}

/** The datapad's tree, where everything open to the player can be chosen, unless the datapad is read-only. */
function EncryptableDatapad({
  datapad,
  view,
  onView,
  onChoose,
}: {
  readonly datapad: DatapadToEncrypt;
  readonly view: OpenedDatapadView;
  readonly onView: (change: (view: OpenedDatapadView) => OpenedDatapadView) => void;
  readonly onChoose: (item: ChosenItem) => void;
}) {
  const { t } = useLocale();
  const { name, folders, files, isReadWrite, isProtected, levelsHref, itemLevelsHrefs } = datapad;
  const encryptLabel = (itemName: string) =>
    t('computer.encryptItem').replace('{0}', () => itemName);
  if (isProtected) {
    return (
      <StatusMessage kind="warning">
        <p>
          <LockMark>{t('computer.encryptLocked')}</LockMark>
        </p>
      </StatusMessage>
    );
  }
  const choose = (itemId: string, itemName: string) => {
    const href = itemLevelsHrefs.get(itemId);
    if (href !== undefined) {
      onChoose({ name: itemName, levelsHref: href });
    }
  };
  return (
    <>
      {folders.length + files.length === 0 ? (
        <p role="status">{t('datapadReader.empty')}</p>
      ) : (
        <ContentTreeView
          label={name}
          folders={folders}
          files={files}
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
          {...(isReadWrite
            ? {
                onOpenFile: ({ fileId, title }) => choose(fileId, title),
                fileWords: { label: 'computer.encryptItem', mark: 'encryption.encrypt' },
              }
            : {})}
          renderFolderActions={(folder) =>
            itemLevelsHrefs.has(folder.folderId) && (
              <HudButton
                aria-label={encryptLabel(folder.name)}
                onClick={() => choose(folder.folderId, folder.name)}
              >
                {t('encryption.encrypt')}
              </HudButton>
            )
          }
        />
      )}
      {isReadWrite && [...folders, ...files].some(({ isLocked }) => isLocked) && (
        <p>{t('computer.encryptLocked')}</p>
      )}
      {levelsHref !== null && (
        <HudButton variant="main" onClick={() => onChoose({ name, levelsHref })}>
          {encryptLabel(name)}
        </HudButton>
      )}
    </>
  );
}
