import { useState, type FormEvent } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import type { LevelChange } from '../encryption/encryptionRequest';
import type { MoveDestination } from '../encryption/keptEncryptions';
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
} from './storage';
import { alreadyRemoved, moveItem, type ExistingStorageItem } from './storageCommands';
import {
  levelsOfMove,
  levelToEnter,
  type PlacedItem,
  type StorageDestination,
} from './storageTree';
import { DestinationField } from './DestinationField';
import { useStorageEncryption } from './StorageEncryption';

const levelsChangedCode = 'errors.encryptionLevelsChanged';
const encryptionNeededCode = 'errors.encryptionNeeded';

/** A move that waits for the player, since it lowers the protection or needs an encryption. */
interface MoveQuestion extends LevelChange {
  /** The levels the player saw before were out of date. */
  readonly hasChanged: boolean;
  /** The level to encrypt at first; `null` for a move that lowers the protection. */
  readonly neededLevel: number | null;
}

/**
 * Moves a folder or file into another folder. A move has no typed text, so one refused as out of date only says so and
 * offers **Reload**. One that lowers the protection asks first, with the old and the new level (WEBFORM-08), and one into
 * an encrypted folder may need an encryption (SPEC-73).
 */
export function StorageMoveForm({
  target,
  name,
  placed,
  storage,
  destinations,
  requests,
  readStorage,
  isLostAccess,
  onMoved,
  onEncrypt,
  onRemoved,
  onReload,
  onCancel,
}: {
  readonly target: ExistingStorageItem;
  readonly name: string;
  readonly placed: PlacedItem;
  readonly storage: Storage;
  readonly destinations: readonly StorageDestination[];
  readonly requests: ClientRequests;
  /** Reads the levels again when the server says that they have changed. */
  readonly readStorage: () => Promise<Storage>;
  readonly isLostAccess: (code: string) => boolean;
  /** Receives the item's version after the move. */
  readonly onMoved: (version: number) => void;
  /** The player wants to encrypt the item, to move it into this folder. */
  readonly onEncrypt: (destination: MoveDestination) => void;
  readonly onRemoved: () => void;
  readonly onReload: () => void;
  readonly onCancel: () => void;
}) {
  const { t } = useLocale();
  const { kept } = useStorageEncryption(target);
  const [current, setCurrent] = useState(target);
  /** The Storage as it was read again after the levels had changed. */
  const [reread, setReread] = useState<Storage | null>(null);
  const [destination, setDestination] = useState(placed.parentFolderId);
  const [question, setQuestion] = useState<MoveQuestion | null>(null);
  const [moving, setMoving] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);

  /** @returns `null` when the move can go on without asking. */
  function questionIn(read: Storage | null, hasChanged: boolean): MoveQuestion | null {
    const levels = levelsIn(read);
    const neededLevel = levelToEnter(read ?? storage, target, destination);
    return neededLevel !== null || isLowered(levels)
      ? { ...levels, hasChanged, neededLevel }
      : null;
  }

  function levelsIn(read: Storage | null): LevelChange {
    const item = read === null ? placed : (placeIn(read, target) ?? placed);
    return levelsOfMove(read ?? storage, item, destination);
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
      if (code === levelsChangedCode || code === encryptionNeededCode) {
        await compareAgain();
      } else {
        fail(code);
      }
    }
  }

  async function compareAgain() {
    try {
      const latest = await readStorage();
      setReread(latest);
      const next = questionIn(latest, true);
      if (next !== null) {
        setMoving(false);
        setQuestion(next);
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
    const next = questionIn(reread, false);
    if (next !== null) {
      setFailure(null);
      setQuestion(next);
    } else {
      void move(levelsIn(reread));
    }
  }

  const stopsKept = kept !== null && kept.destination?.folderId !== destination;

  function encryptFirst() {
    const folder = (reread ?? storage).folders.find(({ folderId }) => folderId === destination);
    if (folder !== undefined) {
      setQuestion(null);
      onEncrypt({ folderId: folder.folderId, name: folder.name });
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
        label={t(
          (question?.neededLevel ?? null) === null
            ? 'encryption.moveAnyway'
            : 'encryption.encryptAndMove',
        )}
        onDismiss={() => setQuestion(null)}
      >
        {question !== null && (
          <StatusMessage kind="warning" role="alert">
            {question.hasChanged && <p>{t('encryption.levelsChanged')}</p>}
            <p>
              {question.neededLevel === null
                ? t('encryption.moveLowers')
                    .replace('{0}', String(question.levelBefore))
                    .replace('{1}', String(question.levelAfter))
                : t('encryption.moveNeedsGame').replace('{0}', String(question.neededLevel))}
            </p>
            {question.neededLevel !== null && stopsKept && <p>{t('encryption.moveStopsOther')}</p>}
            <div className="form-buttons">
              {question.neededLevel === null ? (
                <HudButton variant="main" onClick={() => void move(question)}>
                  {t('encryption.moveAnyway')}
                </HudButton>
              ) : (
                <HudButton variant="main" onClick={encryptFirst}>
                  {t('encryption.encryptAndMove')}
                </HudButton>
              )}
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
