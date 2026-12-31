import { useState } from 'react';
import { withFolderToggled, type TreeSort } from '../content/contentTree';
import { ContentTreeView } from '../content/ContentTreeView';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import type { HackedTarget } from '../hacking/HackingChallengeLayer';
import type { ChallengeTarget } from '../hacking/hackingChallenge';
import { RunningChallengeOffer } from '../hacking/RunningChallengeOffer';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';
import { useSessionState } from '../signedIn/sessionMemory';
import type { BreachedPlaceProps } from './BreachedNetworkPage';
import {
  breachFileGoneCode,
  breachFileLockedCode,
  fileTarget,
  folderTarget,
  loadBreachFiles,
  type BreachFiles,
} from './breachFiles';
import { BreachFileView } from './BreachFileView';
import type { GoToNodePlace, NodePlace } from './breachNode';
import type { NodeHacking } from './NodeChallenge';
import { useBreachLoad } from './useBreachLoad';

interface TreeState {
  readonly sort: TreeSort;
  readonly openFolderIds: ReadonlySet<string>;
}

interface StorageProps extends BreachedPlaceProps {
  readonly filesHref: string;
  /** The open Storage, and the file of it that is read. */
  readonly place: NodePlace;
  readonly onPlace: GoToNodePlace;
  readonly hacking: NodeHacking;
  readonly title: string;
  readonly datapadName: string | null;
}

/** The folders and files of an open Storage, or one of its files (WEBFORM-11). The hacker can change nothing. */
export function BreachStorage(storage: StorageProps) {
  const { filesHref, place, onPlace, hacking, datapadName, isLostAccess } = storage;
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [readings, setReadings] = useState(0);
  const load = useBreachLoad(
    () => loadBreachFiles(client, filesHref),
    readings + hacking.changes,
    isLostAccess,
  );
  const readAgain = () => setReadings((count) => count + 1);

  // A file just hacked waits until the panel in front of it is closed, so the hacker sees its text decode.
  if (load.state === 'loading' || (place.fileId !== null && !hacking.isIdle)) {
    return <LoadingLine />;
  }
  if (load.state === 'failed') {
    return (
      <LoadFailure code={load.code} onRetry={readAgain}>
        <HudButton onClick={() => onPlace({ ...place, nodeId: null, fileId: null })}>
          {t('breach.backToNodes')}
        </HudButton>
      </LoadFailure>
    );
  }
  if (place.fileId === null) {
    return <StorageTree tree={load.value} {...storage} />;
  }

  const back = (
    <HudButton onClick={() => onPlace({ ...place, fileId: null })}>
      {t('breach.backToFiles')}
    </HudButton>
  );
  const file = load.value.files.find(({ fileId }) => fileId === place.fileId);
  return file?.open == null ? (
    <LoadFailure
      code={file === undefined ? breachFileGoneCode : breachFileLockedCode}
      onRetry={readAgain}
    >
      {back}
    </LoadFailure>
  ) : (
    <BreachFileView
      open={file.open}
      datapadName={datapadName}
      isLostAccess={isLostAccess}
      onGone={readAgain}
      back={back}
    />
  );
}

function StorageTree({
  tree,
  title,
  place,
  onPlace,
  hacking,
  challengesHref,
  isLostAccess,
}: StorageProps & { readonly tree: BreachFiles }) {
  const { t } = useLocale();
  const [view, setView] = useSessionState<TreeState>(`breach.tree ${place.nodeId ?? ''}`, () => ({
    sort: 'name',
    openFolderIds: new Set(),
  }));

  function hack(target: HackedTarget, running: string | null) {
    hacking.play(target, running, () => {
      if (target.kind === 'personalFile') {
        onPlace({ ...place, fileId: target.id });
      } else {
        setView((current) => ({
          ...current,
          openFolderIds: new Set([...current.openFolderIds, target.id]),
        }));
      }
    });
  }

  function knownTarget({ kind, id }: ChallengeTarget): HackedTarget | null {
    const targets =
      kind === 'personalFolder' ? tree.folders.map(folderTarget) : tree.files.map(fileTarget);
    return targets.find((target) => target.kind === kind && target.id === id) ?? null;
  }

  const isEmpty = (folderId: string) =>
    ![...tree.folders, ...tree.files].some(({ parentFolderId }) => parentFolderId === folderId);

  return (
    <TitledPanel title={title} className="network-panel">
      {hacking.isIdle && (
        <RunningChallengeOffer
          challengesHref={challengesHref}
          nameOf={(target) => knownTarget(target)?.name ?? null}
          isLostAccess={isLostAccess}
          onContinue={({ target, href }) => {
            const known = knownTarget(target);
            if (known !== null) {
              hack(known, href);
            }
          }}
        />
      )}
      <ContentTreeView
        label={title}
        folders={tree.folders}
        files={tree.files}
        sorts={['name', 'created', 'changed']}
        sort={view.sort}
        openFolderIds={view.openFolderIds}
        onSort={(sort) => setView((current) => ({ ...current, sort }))}
        onToggle={({ folderId }) =>
          setView((current) => ({
            ...current,
            openFolderIds: withFolderToggled(current.openFolderIds, folderId),
          }))
        }
        onOpenFile={({ fileId }) => onPlace({ ...place, fileId })}
        renderFolderActions={({ folderId, isLocked }) =>
          !isLocked &&
          isEmpty(folderId) && <span className="tree-item-mark">{t('breach.emptyFolder')}</span>
        }
        hacking={{
          onFolder: (folder) => hack(folderTarget(folder), null),
          onFile: (file) => hack(fileTarget(file), null),
        }}
      />
      <div className="list-panel-actions">
        <HudButton onClick={() => onPlace({ ...place, nodeId: null, fileId: null })}>
          {t('breach.backToNodes')}
        </HudButton>
      </div>
    </TitledPanel>
  );
}
