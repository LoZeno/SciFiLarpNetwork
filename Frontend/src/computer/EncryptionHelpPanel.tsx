import { useState } from 'react';
import { EncryptionMinigame } from '../encryption/EncryptionMinigame';
import { HudButton } from '../hud/HudButton';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { Fact } from '../identification/Fact';
import type { OpenedEncryptionRequest } from './computer';

/** A request the helper opened: what it is about, then the minigame that ends with their approval. */
export function EncryptionHelpPanel({
  request: { itemKind, ownerInboxName, level, approve },
  isLostAccess,
  onClose,
}: {
  readonly request: OpenedEncryptionRequest;
  readonly isLostAccess: (code: string) => boolean;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  const [isStarted, setIsStarted] = useState(false);
  return (
    <div className="front-panel">
      <TitledPanel title={t('computer.encryptionRequests')} className="encryption-panel">
        {isStarted ? (
          // In place of the facts, so that the progress and the result fit on the screen without scrolling.
          <EncryptionMinigame level={level} approve={approve} isLostAccess={isLostAccess} />
        ) : (
          <dl className="property-list">
            {ownerInboxName !== null && <Fact term={t('computer.owner')}>{ownerInboxName}</Fact>}
            <Fact term={t('computer.item')}>{t(`encryption.${itemKind}`)}</Fact>
            <Fact term={t('computer.levelGiven')}>{level}</Fact>
          </dl>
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
