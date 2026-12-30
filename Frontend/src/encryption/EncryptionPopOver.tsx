import { useEffect, useRef, useState, type RefObject } from 'react';
import { isRefusal } from '../api/clientRequests';
import type { SirenAction } from '../api/siren';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey, type MessageKey } from '../i18n/messages';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import type { ActionValue } from '../api/client';
import { EncryptionLayer } from './EncryptionLayer';
import { EncryptionProgress } from './EncryptionProgress';
import {
  cancelEncryptionRequest,
  requestEncryption,
  resumeEncryptionRequest,
  type EncryptionComparison,
  type EncryptionRequest,
} from './encryptionRequest';
import { useKeptEncryption, type MoveDestination } from './keptEncryptions';
import { useEncryptionRequest } from './useEncryptionRequest';

const levelsChangedCode = 'errors.encryptionLevelsChanged';
const notFoundCode = 'errors.notFound';
const contentGrewCode = 'errors.encryptionContentGrew';

interface EncryptionPopOverProps<Saved> {
  readonly name: string;
  /** What the request is kept for once a helper has opened it. */
  readonly subject: string;
  /** Asks for a helper. */
  readonly request: SirenAction;
  /** The encrypted folder to move into; `null` when it is encrypted where it is. */
  readonly destination?: MoveDestination | null;
  /** Said above the request, such as why it is needed. */
  readonly intro?: string | null;
  /** Confirms the approved request, which saves the helper's level; the same call again after a lost answer. */
  readonly encrypt: (
    encryptionRequestId: string,
    comparison: EncryptionComparison,
  ) => Promise<Saved>;
  readonly isLostAccess: (code: string) => boolean;
  /** Receives what `encrypt` answered, and the level the helper gave. */
  readonly onEncrypted: (saved: Saved, level: number) => void;
  /** @param isOutdated What the client knows of the item may be out of date, so it is to be read again. */
  readonly onClose: (isOutdated: boolean) => void;
}

/**
 * **Encrypt** on a folder or file, on the inbox or on the Storage (WEBFORM-08, SPEC-69): asks for a helper, then says
 * what their level does and saves it only when the owner confirms. Closing the pop-over gives the request up,
 * unless a helper has opened it: then it is kept, so that a long game is not lost (SPEC-73).
 */
export function EncryptionPopOver<Saved>({
  open,
  ...props
}: EncryptionPopOverProps<Saved> & { readonly open: boolean }) {
  const { t } = useLocale();
  return (
    <EncryptionLayer
      open={open}
      label={t(
        (props.destination ?? null) === null ? 'encryption.encrypt' : 'encryption.encryptAndMove',
      )}
    >
      {(dismiss) => <OpenEncryption {...props} dismiss={dismiss} />}
    </EncryptionLayer>
  );
}

function OpenEncryption<Saved>({
  name,
  subject,
  request: requestAction,
  destination = null,
  intro = null,
  encrypt,
  isLostAccess,
  onEncrypted,
  onClose,
  dismiss,
}: EncryptionPopOverProps<Saved> & { readonly dismiss: RefObject<() => void> }) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [held, hold] = useState<EncryptionRequest | null>(null);
  const [confirming, setConfirming] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);
  /** A confirmation got no answer, so it may have been saved; the same one is sent again. */
  const [isUnanswered, setIsUnanswered] = useState(false);
  /** The comparison the server refused as out of date, which cannot be confirmed again. */
  const [refused, setRefused] = useState<EncryptionComparison | null>(null);
  const keeping = useKeptEncryption(client, subject);
  const hasLeft = useRef(false);
  /** The next request is a new one, although one is kept. */
  const asksAnew = useRef(false);
  const requesting = useEncryptionRequest({
    client,
    held,
    hold,
    create: async () => {
      const { kept, giveUp } = keeping;
      const canResume = kept?.destination?.folderId === destination?.folderId && !asksAnew.current;
      hasLeft.current = false;
      if (kept !== null && canResume) {
        return resumeEncryptionRequest(client, kept);
      }
      const values: Readonly<Record<string, ActionValue>> =
        destination === null ? {} : { parentFolderId: destination.folderId };
      const created = await requestEncryption(client, requestAction, values);
      asksAnew.current = false;
      if (!hasLeft.current) {
        giveUp();
      }
      return created;
    },
    isPaused: confirming || isUnanswered,
    isLostAccess,
  });
  const keepStarted = useRef((_request: EncryptionRequest) => {});
  keepStarted.current = (request) => {
    if (request.state === 'over') {
      keeping.drop();
    } else if (request.isStarted && keeping.kept?.href !== request.href) {
      keeping.keep(request, destination);
    }
  };
  useEffect(() => {
    if (held !== null) {
      keepStarted.current(held);
    }
  }, [held]);

  const leave = useRef(() => {});
  leave.current = () => {
    // Cancelling could overtake a confirmation the server has yet to handle, and make it refuse that one.
    if (confirming || isUnanswered || hasLeft.current) {
      return;
    }
    hasLeft.current = true;
    if (held === null) {
      requesting.cancel();
      return;
    }
    requesting.finish();
    if (held.state !== 'over' && !held.isStarted) {
      void giveUpUnlessStarted(held);
    }
  };
  useEffect(() => () => leave.current(), []);

  /** A helper may have opened it since the last check. With no answer it is kept, and runs out soon if nobody has. */
  async function giveUpUnlessStarted(request: EncryptionRequest) {
    const latest = await resumeEncryptionRequest(client, request).catch(() => null);
    if (latest === null) {
      keeping.keep(request, destination);
    } else if (latest.isStarted) {
      keepStarted.current(latest);
    } else {
      cancelEncryptionRequest(client, latest);
    }
  }

  /** The approval has nothing left to encrypt, or no folder to move it into. */
  const isUseless = held !== null && (failure === notFoundCode || isForRemovedItem(held));
  const isGone = isUseless || requesting.failure?.code === notFoundCode;
  const goneText: MessageKey = destination === null ? notFoundCode : 'encryption.moveGone';

  function close() {
    if (!confirming) {
      leave.current();
      if (isUseless) {
        keeping.giveUp();
      }
      onClose(isGone || isUnanswered);
    }
  }
  dismiss.current = close;

  function startAgain() {
    setFailure(null);
    requesting.start();
  }

  /** The approval no longer covers the item, so the owner needs another one. */
  function askAnew() {
    asksAnew.current = true;
    startAgain();
  }

  async function confirm(request: EncryptionRequest, comparison: EncryptionComparison) {
    setConfirming(true);
    setFailure(null);
    setRefused(null);
    try {
      const saved = await encrypt(request.encryptionRequestId, comparison);
      requesting.finish();
      hasLeft.current = true;
      keeping.drop();
      onEncrypted(saved, request.level ?? comparison.levelAfter);
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (isLostAccess(code)) {
        return;
      }
      setConfirming(false);
      setIsUnanswered(!isRefusal(error));
      setFailure(code);
      setRefused(isOutOfDate(code) ? comparison : null);
    }
  }

  function renderConfirmation(request: EncryptionRequest) {
    const { comparison } = request;
    if (comparison === null) {
      return (
        <StatusMessage kind="error">
          <p>{t(goneText)}</p>
        </StatusMessage>
      );
    }
    const raises = comparison.levelAfter > comparison.levelBefore;
    return (
      <>
        <LevelEffect comparison={comparison} isMove={destination !== null} />
        <div className="form-buttons">
          <HudButton
            variant="main"
            disabled={confirming || comparison === refused}
            onClick={() => void confirm(request, comparison)}
          >
            {t(confirmText(raises, destination !== null))}
          </HudButton>
          {failure === contentGrewCode && (
            <HudButton disabled={confirming} onClick={askAnew}>
              {t('encryption.newCode')}
            </HudButton>
          )}
          {confirming && <LoadingSign />}
        </div>
      </>
    );
  }

  return (
    <div className="front-panel">
      <TitledPanel
        title={`${t(destination === null ? 'encryption.encrypt' : 'encryption.encryptAndMove')}: ${name}`}
        className="minigame-panel"
      >
        {intro !== null && <p>{intro}</p>}
        {failure !== null && (
          <StatusMessage kind="error">
            <p>{t(failureText(failure, goneText))}</p>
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

function failureText(code: string, goneText: MessageKey): MessageKey {
  if (code === notFoundCode) {
    return goneText;
  }
  return isOutOfDate(code) ? 'encryption.levelsChanged' : errorMessageKey(code);
}

/** The refusal says that the comparison shown is not the one now. */
function isOutOfDate(code: string): boolean {
  return code === levelsChangedCode || code === 'errors.changedOnAnotherDevice';
}

function confirmText(raises: boolean, isMove: boolean): MessageKey {
  if (isMove) {
    return raises ? 'encryption.confirmMove' : 'encryption.moveAnyway';
  }
  return raises ? 'encryption.confirm' : 'encryption.confirmAnyway';
}

/** The server compares levels for every approved request whose item, and folder to move it into, are still there. */
function isForRemovedItem({ state, comparison }: EncryptionRequest): boolean {
  return state === 'approved' && comparison === null;
}

/** Says what the approved level does to the level that protects what is encrypted. */
function LevelEffect({
  comparison,
  isMove,
}: {
  readonly comparison: EncryptionComparison;
  readonly isMove: boolean;
}) {
  const { t } = useLocale();
  const { levelBefore, levelAfter } = comparison;
  if (levelAfter > levelBefore) {
    return <p role="status">{withLevels(t('encryption.raises'), levelBefore, levelAfter)}</p>;
  }
  const lowers: MessageKey = isMove ? 'encryption.moveLowers' : 'encryption.lowers';
  const text = levelAfter < levelBefore ? lowers : 'encryption.noEffect';
  return (
    <StatusMessage kind="warning" role="alert">
      <p>{withLevels(t(text), levelBefore, levelAfter)}</p>
    </StatusMessage>
  );
}

function withLevels(text: string, before: number, after: number): string {
  return text.replace('{0}', String(before)).replace('{1}', String(after));
}
