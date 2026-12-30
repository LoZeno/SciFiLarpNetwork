import { useState } from 'react';
import type { SirenAction } from '../api/siren';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { EncryptionLevelField } from './EncryptionLevelField';
import { choiceOf } from './encryptionGame';
import { EncryptionMinigame } from './EncryptionMinigame';
import {
  approveEncryption,
  neededLevel,
  openEncryptionRequest,
  type OpenedEncryptionRequest,
} from './encryptionRequest';
import { levelBegun } from './savedProgress';

/** **Approve it myself**: opens the owner's request as a helper does, which also gives it the time for the minigame. */
export function OwnApprovalButton({
  code,
  open,
  isLostAccess,
  onOpened,
}: {
  readonly code: string;
  readonly open: SirenAction;
  readonly isLostAccess: (code: string) => boolean;
  readonly onOpened: (request: OpenedEncryptionRequest) => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [isOpening, setIsOpening] = useState(false);
  const [failure, setFailure] = useState<{
    readonly code: string;
    readonly neededLevel: string;
  } | null>(null);

  async function openOwn() {
    setIsOpening(true);
    setFailure(null);
    try {
      onOpened(await openEncryptionRequest(client, open, code));
    } catch (error: unknown) {
      const failedCode = errorCodeOf(error);
      if (!isLostAccess(failedCode)) {
        setFailure({ code: failedCode, neededLevel: neededLevel(error) });
        setIsOpening(false);
      }
    }
  }

  return (
    <>
      {failure !== null && (
        <StatusMessage kind="error">
          <p>{t(errorMessageKey(failure.code)).replace('{0}', failure.neededLevel)}</p>
        </StatusMessage>
      )}
      <div className="form-buttons">
        <HudButton variant="main" disabled={isOpening} onClick={() => void openOwn()}>
          {t('encryption.approveMyself')}
        </HudButton>
        {isOpening && <LoadingSign />}
      </div>
    </>
  );
}

/** The owner as their own helper: they choose the level, then play the minigame. */
export function OwnApproval({
  request,
  isLostAccess,
  onFinished,
  onAnswered,
}: {
  readonly request: OpenedEncryptionRequest;
  readonly isLostAccess: (code: string) => boolean;
  readonly onFinished: () => void;
  readonly onAnswered: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const { approve, choices, gameId, maxKeystrokesPerSecond } = request;
  const [level, setLevel] = useState(() => levelBegun(gameId));
  const [isStarted, setIsStarted] = useState(false);
  const choice = choiceOf(choices, level);
  if (choice === null) {
    return null;
  }
  return isStarted ? (
    <EncryptionMinigame
      game={{ gameId, choice, maxKeystrokesPerSecond }}
      canComeBack={request.itemKind !== 'message'}
      send={(requestId) => approveEncryption(client, approve, requestId, choice.level)}
      isLostAccess={isLostAccess}
      onFinished={onFinished}
      onAnswered={onAnswered}
    />
  ) : (
    <>
      <EncryptionLevelField
        choices={choices}
        level={choice.level}
        isFixed={request.isMove}
        takesFocus
        onChange={setLevel}
      />
      <div className="form-buttons">
        <HudButton variant="main" onClick={() => setIsStarted(true)}>
          {t('computer.start')}
        </HudButton>
      </div>
    </>
  );
}
