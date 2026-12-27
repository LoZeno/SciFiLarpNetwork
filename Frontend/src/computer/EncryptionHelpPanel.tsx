import { useState } from 'react';
import { EncryptionLevelField } from '../encryption/EncryptionLevelField';
import { EncryptionMinigame } from '../encryption/EncryptionMinigame';
import type { OpenedEncryptionRequest } from '../encryption/encryptionRequest';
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
  const [level, setLevel] = useState(request.highestLevel);
  const [isStarted, setIsStarted] = useState(false);
  return (
    <div className="front-panel">
      <TitledPanel title={t('computer.encryptionRequests')} className="encryption-panel">
        {isStarted ? (
          // In place of the facts, so that the progress and the result fit on the screen without scrolling.
          <EncryptionMinigame request={request} level={level} isLostAccess={isLostAccess} />
        ) : (
          <>
            <dl className="property-list">
              {request.ownerInboxName !== null && (
                <Fact term={t('computer.owner')}>{request.ownerInboxName}</Fact>
              )}
              <Fact term={t('computer.item')}>{t(`encryption.${request.itemKind}`)}</Fact>
            </dl>
            <EncryptionLevelField request={request} level={level} onChange={setLevel} />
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
