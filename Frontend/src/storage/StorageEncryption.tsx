import { useEffect, useRef, useState, type RefObject } from 'react';
import { isRefusal, type ClientRequests } from '../api/clientRequests';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { EncryptionLayer } from '../encryption/EncryptionLayer';
import { EncryptionProgress } from '../encryption/EncryptionProgress';
import {
  requestEncryption,
  type EncryptionComparison,
  type EncryptionRequest,
} from '../encryption/encryptionRequest';
import { useEncryptionRequest } from '../encryption/useEncryptionRequest';
import { LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey, type MessageKey } from '../i18n/messages';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { encryptItem, type ExistingStorageItem } from './storageCommands';

const levelsChangedCode = 'errors.encryptionLevelsChanged';
const notFoundCode = 'errors.notFound';

interface StorageEncryptionProps {
  readonly target: ExistingStorageItem;
  readonly name: string;
  readonly requests: ClientRequests;
  readonly isLostAccess: (code: string) => boolean;
  /** Receives the item's version after the encryption, and the level the helper gave. */
  readonly onEncrypted: (version: number, level: number) => void;
  /** @param isOutdated What the client knows of the item may be out of date, so it is to be read again. */
  readonly onClose: (isOutdated: boolean) => void;
}

/**
 * **Encrypt** on a folder or file (WEBFORM-08): asks for a helper, then says what their level does and saves it only
 * when the owner confirms. Closing the pop-over gives the request up.
 */
export function StorageEncryption({
  open,
  ...props
}: StorageEncryptionProps & { readonly open: boolean }) {
  const { t } = useLocale();
  return (
    <EncryptionLayer open={open} label={t('encryption.encrypt')}>
      {(dismiss) => <OpenEncryption {...props} dismiss={dismiss} />}
    </EncryptionLayer>
  );
}

function OpenEncryption({
  target,
  name,
  requests,
  isLostAccess,
  onEncrypted,
  onClose,
  dismiss,
}: StorageEncryptionProps & { readonly dismiss: RefObject<() => void> }) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [held, hold] = useState<EncryptionRequest | null>(null);
  const [confirming, setConfirming] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);
  /** A confirmation got no answer, so it may have been saved; the same one is sent again. */
  const [isUnanswered, setIsUnanswered] = useState(false);
  /** The comparison the server refused as out of date, which cannot be confirmed again. */
  const [refused, setRefused] = useState<EncryptionComparison | null>(null);
  const requesting = useEncryptionRequest({
    client,
    held,
    hold,
    create: () => requestEncryption(client, target.actions.requestEncryption),
    isPaused: confirming || isUnanswered,
    isLostAccess,
  });
  const leave = useRef(() => undefined as void);
  leave.current = () => {
    // Cancelling could overtake a confirmation the server has yet to handle, and make it refuse that one.
    if (!confirming && !isUnanswered) {
      requesting.cancel();
    }
  };
  useEffect(() => () => leave.current(), []);

  const isGone =
    failure === notFoundCode ||
    requesting.failure?.code === notFoundCode ||
    (held !== null && isForRemovedItem(held));

  function close() {
    if (!confirming) {
      requesting.cancel();
      onClose(isGone || isUnanswered);
    }
  }
  dismiss.current = close;

  function startAgain() {
    setFailure(null);
    requesting.start();
  }

  async function confirm(request: EncryptionRequest, comparison: EncryptionComparison) {
    setConfirming(true);
    setFailure(null);
    setRefused(null);
    try {
      const version = await encryptItem(requests, target, request.encryptionRequestId, comparison);
      requesting.finish();
      onEncrypted(version, request.level ?? comparison.levelAfter);
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (isLostAccess(code)) {
        return;
      }
      setConfirming(false);
      setIsUnanswered(!isRefusal(error));
      setFailure(code);
      setRefused(code === levelsChangedCode ? comparison : null);
    }
  }

  function renderConfirmation(request: EncryptionRequest) {
    const { comparison } = request;
    if (comparison === null) {
      return (
        <StatusMessage kind="error">
          <p>{t(notFoundCode)}</p>
        </StatusMessage>
      );
    }
    const raises = comparison.levelAfter > comparison.levelBefore;
    return (
      <>
        <LevelEffect comparison={comparison} />
        <div className="form-buttons">
          <HudButton
            variant="main"
            disabled={confirming || comparison === refused}
            onClick={() => void confirm(request, comparison)}
          >
            {t(raises ? 'encryption.confirm' : 'encryption.confirmAnyway')}
          </HudButton>
          {confirming && <LoadingSign />}
        </div>
      </>
    );
  }

  return (
    <div className="front-panel">
      <TitledPanel title={`${t('encryption.encrypt')}: ${name}`} className="encryption-panel">
        {failure !== null && (
          <StatusMessage kind="error">
            <p>
              {t(
                failure === levelsChangedCode
                  ? 'encryption.levelsChanged'
                  : errorMessageKey(failure),
              )}
            </p>
          </StatusMessage>
        )}
        {failure !== notFoundCode && (
          <EncryptionProgress
            requesting={{ ...requesting, start: startAgain }}
            isLostAccess={isLostAccess}
          >
            {renderConfirmation}
          </EncryptionProgress>
        )}
        <div className="form-buttons">
          <HudButton disabled={confirming} onClick={close}>
            {t('common.close')}
          </HudButton>
        </div>
      </TitledPanel>
    </div>
  );
}

/** The server compares levels for every approved request whose item is still there. */
function isForRemovedItem({ state, comparison }: EncryptionRequest): boolean {
  return state === 'approved' && comparison === null;
}

/** Says what the approved level does to the highest level on the item's path. */
function LevelEffect({ comparison }: { readonly comparison: EncryptionComparison }) {
  const { t } = useLocale();
  const { levelBefore, levelAfter } = comparison;
  if (levelAfter > levelBefore) {
    return <p role="status">{withLevels(t('encryption.raises'), levelBefore, levelAfter)}</p>;
  }
  const text: MessageKey = levelAfter < levelBefore ? 'encryption.lowers' : 'encryption.noEffect';
  return (
    <StatusMessage kind="warning" role="alert">
      <p>{withLevels(t(text), levelBefore, levelAfter)}</p>
    </StatusMessage>
  );
}

function withLevels(text: string, before: number, after: number): string {
  return text.replace('{0}', String(before)).replace('{1}', String(after));
}
