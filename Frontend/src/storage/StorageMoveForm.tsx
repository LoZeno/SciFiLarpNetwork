import { useState, type FormEvent } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import type { LevelChange } from '../encryption/encryptionRequest';
import { LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { FrontLayer } from '../signedIn/FrontLayer';
import {
  changedOnAnotherDeviceCode,
  removalChangedOnAnotherDeviceCode,
  type Storage,
  type StorageFolder,
} from './storage';
import { alreadyRemoved, moveItem, type ExistingStorageItem } from './storageCommands';
import { levelsOfMove, type PlacedItem, type StorageDestination } from './storageTree';
import { DestinationField } from './DestinationField';

const levelsChangedCode = 'errors.encryptionLevelsChanged';

/** A move that waits for the player, since it lowers the protection. */
interface MoveQuestion extends LevelChange {
  /** The levels the player saw before were out of date. */
  readonly hasChanged: boolean;
}

/**
 * Moves a folder or file into another folder. A move has no typed text, so one refused as out of date only says so and
 * offers **Reload**. One that lowers the protection asks first, with the old and the new level (WEBFORM-08).
 */
export function StorageMoveForm({
  target,
  name,
  placed,
  folders,
  destinations,
  requests,
  readStorage,
  isLostAccess,
  onMoved,
  onRemoved,
  onReload,
  onCancel,
}: {
  readonly target: ExistingStorageItem;
  readonly name: string;
  readonly placed: PlacedItem;
  readonly folders: readonly StorageFolder[];
  readonly destinations: readonly StorageDestination[];
  readonly requests: ClientRequests;
  /** Reads the levels again when the server says that they have changed. */
  readonly readStorage: () => Promise<Storage>;
  readonly isLostAccess: (code: string) => boolean;
  /** Receives the item's version after the move. */
  readonly onMoved: (version: number) => void;
  readonly onRemoved: () => void;
  readonly onReload: () => void;
  readonly onCancel: () => void;
}) {
  const { t } = useLocale();
  const [current, setCurrent] = useState(target);
  /** The Storage as it was read again after the levels had changed. */
  const [reread, setReread] = useState<Storage | null>(null);
  const [destination, setDestination] = useState(placed.parentFolderId);
  const [question, setQuestion] = useState<MoveQuestion | null>(null);
  const [moving, setMoving] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);

  function levelsIn(storage: Storage | null): LevelChange {
    const item = storage === null ? placed : (placeIn(storage, target) ?? placed);
    return levelsOfMove(storage?.folders ?? folders, item, destination);
  }

  async function move(levels: LevelChange) {
    setQuestion(null);
    setMoving(true);
    setFailure(null);
    try {
      const moved = await moveItem(requests, current, destination, levels, setCurrent);
      if (moved === alreadyRemoved) {
        onRemoved();
      } else {
        onMoved(moved);
      }
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (code === levelsChangedCode) {
        await compareAgain();
      } else {
        fail(code);
      }
    }
  }

  async function compareAgain() {
    try {
      const storage = await readStorage();
      setReread(storage);
      const levels = levelsIn(storage);
      if (isLowered(levels)) {
        setMoving(false);
        setQuestion({ ...levels, hasChanged: true });
      } else {
        fail(levelsChangedCode);
      }
    } catch (error: unknown) {
      fail(errorCodeOf(error));
    }
  }

  function fail(code: string) {
    if (!isLostAccess(code)) {
      setFailure(code);
      setMoving(false);
    }
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    if (moving) {
      return;
    }
    const levels = levelsIn(reread);
    if (isLowered(levels)) {
      setFailure(null);
      setQuestion({ ...levels, hasChanged: false });
    } else {
      void move(levels);
    }
  }

  return (
    <TitledPanel
      title={`${t(target.item === 'file' ? 'storage.moveFile' : 'storage.moveFolder')}: ${name}`}
      className="storage-panel"
    >
      {failure === changedOnAnotherDeviceCode ? (
        <StatusMessage kind="error">
          <p>{t(removalChangedOnAnotherDeviceCode)}</p>
          <HudButton variant="main" onClick={onReload}>
            {t('common.reload')}
          </HudButton>
        </StatusMessage>
      ) : (
        <form className="storage-form" noValidate onSubmit={submit}>
          <DestinationField
            destinations={destinations}
            value={destination}
            disabled={moving}
            onChange={setDestination}
          />
          {failure !== null && (
            <StatusMessage kind="error">
              <p>{t(errorMessageKey(failure))}</p>
            </StatusMessage>
          )}
          <div className="form-buttons">
            <HudButton variant="main" type="submit" disabled={moving}>
              {t('storage.move')}
            </HudButton>
            <HudButton disabled={moving} onClick={onCancel}>
              {t('common.cancel')}
            </HudButton>
            {moving && <LoadingSign />}
          </div>
        </form>
      )}
      <FrontLayer
        open={question !== null}
        size="question"
        label={t('encryption.moveAnyway')}
        onDismiss={() => setQuestion(null)}
      >
        {question !== null && (
          <StatusMessage kind="warning" role="alert">
            {question.hasChanged && <p>{t('encryption.levelsChanged')}</p>}
            <p>
              {t('encryption.moveLowers')
                .replace('{0}', String(question.levelBefore))
                .replace('{1}', String(question.levelAfter))}
            </p>
            <div className="form-buttons">
              <HudButton variant="main" onClick={() => void move(question)}>
                {t('encryption.moveAnyway')}
              </HudButton>
              <HudButton onClick={() => setQuestion(null)}>{t('common.cancel')}</HudButton>
            </div>
          </StatusMessage>
        )}
      </FrontLayer>
    </TitledPanel>
  );
}

function isLowered({ levelBefore, levelAfter }: LevelChange): boolean {
  return levelAfter < levelBefore;
}

function placeIn(
  { folders, files }: Storage,
  { item, itemId }: ExistingStorageItem,
): PlacedItem | undefined {
  return item === 'file'
    ? files.find(({ fileId }) => fileId === itemId)
    : folders.find(({ folderId }) => folderId === itemId);
}
