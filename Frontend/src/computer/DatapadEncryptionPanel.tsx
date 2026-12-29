import { useEffect, useRef, useState } from 'react';
import { useLoad } from '../api/useLoad';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { EncryptionLevelField } from '../encryption/EncryptionLevelField';
import { EncryptionMinigame } from '../encryption/EncryptionMinigame';
import { LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey, type MessageKey } from '../i18n/messages';
import { LoadFailure } from '../networks/PlayerShell';
import { changedOnAnotherDeviceCode } from '../storage/storage';
import { encryptDatapadItem, loadEncryptionLevels, type OfferedLevels } from './datapadEncryption';

/**
 * Chooses the new level of a datapad, or of something in it, then plays the minigame that saves it (SPEC-67). The levels
 * and the pace are read once, so the game goes on with them when the settings change meanwhile.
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
  const [isStarted, setIsStarted] = useState(false);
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

  const offered: OfferedLevels | null = load.state === 'loaded' ? load.value : null;
  const encrypt = offered?.encrypt ?? null;
  const level = chosenLevel ?? offered?.highestLevel ?? 0;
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
        {offered !== null &&
          encrypt !== null &&
          (isStarted ? (
            <EncryptionMinigame
              pace={offered.pace}
              level={level}
              sendingText="computer.savingLevel"
              send={(requestId) => encryptDatapadItem(client, encrypt, requestId, level)}
              refusalText={refusalText}
              isLostAccess={isLostAccess}
              onAnswered={onChanged}
            />
          ) : (
            <EncryptionLevelField
              label="computer.newLevel"
              lowestLevel={offered.lowestLevel}
              highestLevel={offered.highestLevel}
              pace={offered.pace}
              level={level}
              onChange={setChosenLevel}
            />
          ))}
        <div className="form-buttons">
          {encrypt !== null && !isStarted && (
            <HudButton variant="main" onClick={() => setIsStarted(true)}>
              {t('computer.start')}
            </HudButton>
          )}
          <HudButton onClick={onClose}>{t('common.close')}</HudButton>
        </div>
      </TitledPanel>
    </div>
  );
}

/** The usual text for a changed item speaks of typed text and of **Reload**, and this panel has neither. */
function refusalText(code: string): MessageKey {
  return code === changedOnAnotherDeviceCode ? 'computer.changedMeanwhile' : errorMessageKey(code);
}
