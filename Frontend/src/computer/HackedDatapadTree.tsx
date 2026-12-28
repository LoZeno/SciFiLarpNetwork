import { withFolderToggled } from '../content/contentTree';
import { ContentTreeView } from '../content/ContentTreeView';
import type { OpenedDatapadView } from '../datapads/openedDatapadView';
import type { ChallengeTarget } from '../hacking/hackingChallenge';
import { HudButton } from '../hud/HudButton';
import { LockMark } from '../hud/LockMark';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import type { HackedDatapad } from './hackedDatapad';

/** What the hacker sees of a datapad: a padlock while it is protected, else its tree with a padlock on each lock. */
export function HackedDatapadTree({
  datapad,
  view,
  onView,
  onHack,
  onRead,
}: {
  readonly datapad: HackedDatapad;
  readonly view: OpenedDatapadView;
  readonly onView: (change: (view: OpenedDatapadView) => OpenedDatapadView) => void;
  readonly onHack: (target: ChallengeTarget) => void;
  /** Reads the datapad on the Datapads screen, on a file when one is given. */
  readonly onRead: (fileId?: string) => void;
}) {
  const { t } = useLocale();
  if (datapad.isProtected) {
    return (
      <>
        <StatusMessage kind="warning">
          <p>{t('datapadReader.protected')}</p>
        </StatusMessage>
        <HudButton
          variant="main"
          onClick={() => onHack({ kind: 'datapad', id: datapad.datapadId })}
        >
          <LockMark>{t('computer.hackItem').replace('{0}', () => datapad.name)}</LockMark>
        </HudButton>
      </>
    );
  }
  return (
    <>
      {datapad.folders.length + datapad.files.length === 0 ? (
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
          onOpenFile={({ fileId }) => onRead(fileId)}
          fileWords={{ label: 'computer.readItemInDatapads', mark: 'computer.readInDatapads' }}
          hacking={{
            onFolder: ({ folderId }) => onHack({ kind: 'datapadFolder', id: folderId }),
            onFile: ({ fileId }) => onHack({ kind: 'datapadFile', id: fileId }),
          }}
        />
      )}
      <HudButton variant="main" onClick={() => onRead()}>
        {t('computer.readInDatapads')}
      </HudButton>
    </>
  );
}
