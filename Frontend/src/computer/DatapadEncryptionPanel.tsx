import { useEffect, useRef, useState } from 'react';
import { useLoad } from '../api/useLoad';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { choiceOf, type EncryptionChoice, type EncryptionGame } from '../encryption/encryptionGame';
import { EncryptionLevelField } from '../encryption/EncryptionLevelField';
import { EncryptionMinigame } from '../encryption/EncryptionMinigame';
import { levelBegun, playedSeconds } from '../encryption/savedProgress';
import { LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey, type MessageKey } from '../i18n/messages';
import { LoadFailure } from '../networks/PlayerShell';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { unreadable } from '../identification/cardIdentification';
import { changedOnAnotherDeviceCode } from '../storage/storage';
import {
  encryptDatapadItem,
  loadEncryptionLevels,
  startDatapadEncryption,
  type OfferedLevels,
} from './datapadEncryption';

/**
 * Chooses the new level of a datapad, or of something in it, then plays the minigame that saves it (SPEC-67). The server
 * fixes the time when the game starts (SPEC-73). When the level or its time is not the one shown before, the player chooses again first.
 */
export function DatapadEncryptionPanel({
  name,
  levelsHref,
  isLostAccess,
  onChanged,
  onClose,
}: {
  readonly name: string;
  readonly levelsHref: string;
  readonly isLostAccess: (code: string) => boolean;
  /** The server accepted or refused the new level, or no longer offers the item. */
  readonly onChanged: () => void;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [attempt, setAttempt] = useState(0);
  const [chosenLevel, setChosenLevel] = useState<number | null>(null);
  const [game, setGame] = useState<EncryptionGame | null>(null);
  const [starting, setStarting] = useState(false);
  const [startFailure, setStartFailure] = useState<string | null>(null);
  /** What the server answered to a start, when it is not what was shown before. */
  const [revised, setRevised] = useState<OfferedLevels | null>(null);
  const load = useLoad(() => loadEncryptionLevels(client, levelsHref), attempt);
  const failedCode = load.state === 'failed' ? load.code : null;
  const onFailed = useRef((_code: string) => {});
  onFailed.current = (code) => {
    if (!isLostAccess(code)) {
      onChanged();
    }
  };

  useEffect(() => {
    if (failedCode !== null) {
      onFailed.current(failedCode);
    }
  }, [failedCode]);

  const offered: OfferedLevels | null = revised ?? (load.state === 'loaded' ? load.value : null);
  const encrypt = offered?.encrypt ?? null;
  const choice =
    offered === null ? null : choiceOf(offered.choices, chosenLevel ?? levelBegun(offered.gameId));

  const played =
    offered === null ? 0 : playedSeconds(offered.gameId, offered.maxKeystrokesPerSecond);

  async function start(shown: EncryptionChoice, offer: NonNullable<OfferedLevels['encrypt']>) {
    setStarting(true);
    setStartFailure(null);
    try {
      const started = await startDatapadEncryption(client, offer, played);
      const { gameId, choices, maxKeystrokesPerSecond } = started;
      const startedChoice = choices.find((other) => other.level === shown.level);
      if (gameId === null && choices.length > 0) {
        throw unreadable();
      }
      if (gameId !== null && startedChoice?.seconds === shown.seconds) {
        setGame({ gameId, choice: startedChoice, maxKeystrokesPerSecond });
      } else {
        setChosenLevel(startedChoice?.level ?? null);
        setRevised(started);
      }
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (isLostAccess(code)) {
        return;
      }
      setStartFailure(code);
      onChanged();
    }
    setStarting(false);
  }

  return (
    <div className="front-panel">
      <TitledPanel
        title={t('computer.encryptItem').replace('{0}', () => name)}
        className="minigame-panel"
      >
        {load.state === 'loading' && <LoadingSign />}
        {load.state === 'failed' && (
          <LoadFailure code={load.code} onRetry={() => setAttempt((count) => count + 1)} />
        )}
        {offered !== null && encrypt === null && <p>{t('computer.noHigherLevel')}</p>}
        {startFailure !== null && (
          <StatusMessage kind="error">
            <p>{t(refusalText(startFailure))}</p>
          </StatusMessage>
        )}
        {revised !== null && encrypt !== null && game === null && startFailure === null && (
          <StatusMessage kind="warning">
            <p>{t('computer.timesChanged')}</p>
          </StatusMessage>
        )}
        {offered !== null &&
          encrypt !== null &&
          choice !== null &&
          (game !== null ? (
            <EncryptionMinigame
              game={game}
              sendingText="computer.savingLevel"
              send={(requestId) =>
                encryptDatapadItem(client, encrypt, requestId, game.choice.level)
              }
              refusalText={refusalText}
              isLostAccess={isLostAccess}
              onAnswered={onChanged}
            />
          ) : (
            <EncryptionLevelField
              label="computer.newLevel"
              choices={offered.choices}
              level={choice.level}
              onChange={setChosenLevel}
            />
          ))}
        <div className="form-buttons">
          {encrypt !== null && choice !== null && game === null && (
            <HudButton
              variant="main"
              disabled={starting}
              onClick={() => void start(choice, encrypt)}
            >
              {t('computer.start')}
            </HudButton>
          )}
          {starting && <LoadingSign />}
          <HudButton onClick={onClose}>{t('common.close')}</HudButton>
        </div>
      </TitledPanel>
    </div>
  );
}

/**
 * The usual text for a changed item speaks of typed text and of **Reload**, and the one for more contents of asking a helper
 * again. This panel has none of them.
 */
function refusalText(code: string): MessageKey {
  switch (code) {
    case changedOnAnotherDeviceCode:
      return 'computer.changedMeanwhile';
    case 'errors.encryptionContentGrew':
      return 'computer.contentGrew';
    default:
      return errorMessageKey(code);
  }
}
