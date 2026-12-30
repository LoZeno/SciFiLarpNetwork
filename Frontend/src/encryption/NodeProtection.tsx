import { useState } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import type { SirenAction } from '../api/siren';
import { HudButton } from '../hud/HudButton';
import { LockMark } from '../hud/LockMark';
import { SuccessNotice } from '../hud/SuccessNotice';
import { useLocale } from '../i18n/LocaleProvider';
import { EncryptionInProgress } from './EncryptionInProgress';
import { EncryptionMark } from './EncryptionMark';
import { EncryptionPopOver } from './EncryptionPopOver';
import { EncryptionRanOut } from './EncryptionRanOut';
import type { EncryptionComparison } from './encryptionRequest';
import { useKeptEncryption } from './keptEncryptions';

/** The level of an inbox or a Storage as a whole, which hackers inside the network must beat to open it (SPEC-69). */
export interface ProtectedNode {
  readonly kind: 'inbox' | 'storage';
  /** 0 while it is not protected. */
  readonly level: number;
  readonly requestEncryption: SirenAction;
  readonly encrypt: SirenAction;
}

/**
 * Whether the inbox or the Storage is protected, under the title of its page, with **Encrypt** beside it. Only its owner
 * sees it.
 */
export function NodeProtection({
  node,
  requests,
  isLostAccess,
  onChanged,
}: {
  readonly node: ProtectedNode;
  /** Closed through the close action of the same area when an answer is lost. */
  readonly requests: ClientRequests;
  readonly isLostAccess: (code: string) => boolean;
  /** The level changed or may have changed, so it is to be read again. */
  readonly onChanged: () => void;
}) {
  const { t } = useLocale();
  const [encrypting, setEncrypting] = useState(false);
  const [saved, setSaved] = useState<{ readonly id: string; readonly level: number } | null>(null);
  const [hasRunOut, setHasRunOut] = useState(false);
  const name = t(`encryption.${node.kind}`);
  const { kept, drop, giveUp } = useKeptEncryption(useDeviceApiClient(), node.kind);

  function openEncryption() {
    setSaved(null);
    setHasRunOut(false);
    setEncrypting(true);
  }

  async function encrypt(encryptionRequestId: string, comparison: EncryptionComparison) {
    const command = {
      kind: node.kind === 'inbox' ? 'encryptInbox' : 'encryptStorage',
      subject: node.kind,
      action: node.encrypt,
      values: { encryptionRequestId, ...comparison },
    };
    await requests.settle(command);
    await requests.send(command);
    return encryptionRequestId;
  }

  return (
    <div className="node-protection">
      <div className="node-protection-state">
        {node.level === 0 ? (
          <LockMark isOpen>{t('encryption.notProtected')}</LockMark>
        ) : (
          <EncryptionMark level={node.level} />
        )}
        {kept === null && (
          <HudButton aria-label={`${t('encryption.encrypt')}: ${name}`} onClick={openEncryption}>
            {t('encryption.encrypt')}
          </HudButton>
        )}
      </div>
      {kept !== null && (
        <EncryptionInProgress
          key={kept.href}
          href={kept.href}
          name={name}
          isPaused={encrypting}
          onContinue={openEncryption}
          onCancel={giveUp}
          onOver={(ranOut) => {
            setHasRunOut(ranOut);
            drop();
            onChanged();
          }}
        />
      )}
      {hasRunOut && <EncryptionRanOut name={name} onClose={() => setHasRunOut(false)} />}
      {node.level === 0 && <p>{t('encryption.notProtectedHelp')}</p>}
      {saved !== null && (
        <SuccessNotice key={saved.id} onClose={() => setSaved(null)}>
          <p>{t('encryption.saved').replace('{0}', String(saved.level))}</p>
        </SuccessNotice>
      )}
      <EncryptionPopOver
        open={encrypting}
        name={name}
        subject={node.kind}
        request={node.requestEncryption}
        encrypt={encrypt}
        isLostAccess={isLostAccess}
        onEncrypted={(id, level) => {
          setEncrypting(false);
          setSaved({ id, level });
          onChanged();
        }}
        onClose={(isOutdated) => {
          setEncrypting(false);
          if (isOutdated) {
            onChanged();
          }
        }}
      />
    </div>
  );
}
