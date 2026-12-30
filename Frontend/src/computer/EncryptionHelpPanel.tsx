import { useState } from 'react';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { choiceOf } from '../encryption/encryptionGame';
import { EncryptionLevelField } from '../encryption/EncryptionLevelField';
import { EncryptionMinigame } from '../encryption/EncryptionMinigame';
import { approveEncryption, type OpenedEncryptionRequest } from '../encryption/encryptionRequest';
import { levelBegun } from '../encryption/savedProgress';
import { HudButton } from '../hud/HudButton';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { Fact } from '../identification/Fact';

/** A request the helper opened: what it is about and the level to give, then the minigame that ends with their approval. */
export function EncryptionHelpPanel({
  request,
  isLostAccess,
  onClose,
}: {
  readonly request: OpenedEncryptionRequest;
  readonly isLostAccess: (code: string) => boolean;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const { approve, choices, gameId, maxKeystrokesPerSecond } = request;
  const [level, setLevel] = useState(() => levelBegun(gameId));
  const [isStarted, setIsStarted] = useState(false);
  const choice = choiceOf(choices, level);
  return (
    <div className="front-panel">
      <TitledPanel title={t('computer.encryptionRequests')} className="minigame-panel">
        {isStarted && choice !== null ? (
          // In place of the facts, so that the progress and the result fit on the screen without scrolling.
          <EncryptionMinigame
            game={{ gameId, choice, maxKeystrokesPerSecond }}
            send={(requestId) => approveEncryption(client, approve, requestId, choice.level)}
            isLostAccess={isLostAccess}
          />
        ) : (
          <>
            <dl className="property-list">
              {request.ownerInboxName !== null && (
                <Fact term={t('computer.owner')}>{request.ownerInboxName}</Fact>
              )}
              <Fact term={t('computer.item')}>{t(`encryption.${request.itemKind}`)}</Fact>
            </dl>
            {choice !== null && (
              <EncryptionLevelField
                choices={choices}
                level={choice.level}
                isFixed={request.isMove}
                onChange={setLevel}
              />
            )}
          </>
        )}
        <div className="form-buttons">
          {!isStarted && (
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
