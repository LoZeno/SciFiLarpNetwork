import { useEffect, useRef, useState } from 'react';
import { LoadingSign } from '../hud/Crt';
import { focusQuietly } from '../hud/focusPanel';
import { HudButton } from '../hud/HudButton';
import { HudField } from '../hud/HudField';
import { StatusMessage } from '../hud/StatusMessage';
import { Unrolling } from '../hud/Unrolling';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { QrCapture } from '../scanning/QrCapture';
import { Fact } from '../identification/Fact';
import type { QrScanner } from '../scanning/qrScanner';
import { ChallengeCooldown } from './ChallengeCooldown';
import type { HackedTarget } from './HackingChallengeLayer';

/**
 * Starts a challenge, with a plug when the target takes one. Only the **Start** button starts it, because a start can
 * spend a use of the plug: neither a scanned code nor the Enter of a hardware scanner does (SPEC-64).
 */
export function ChallengeStartForm({
  target: { name, level, takesPlug },
  scanner,
  failure,
  cooldownSeconds,
  isAnotherTry,
  starting,
  onStart,
  onCooldownOver,
  onCancel,
}: {
  readonly target: HackedTarget;
  readonly scanner?: QrScanner;
  /** The code of the error that refused the last start. */
  readonly failure: string | null;
  /** The wait before the next try; `null` for none. */
  readonly cooldownSeconds: number | null;
  /** The player came back to the form in a panel that is open already, so nothing else moves the focus. */
  readonly isAnotherTry: boolean;
  readonly starting: boolean;
  /** @param plugCode Empty for no plug. */
  readonly onStart: (plugCode: string) => void;
  readonly onCooldownOver: () => void;
  readonly onCancel: () => void;
}) {
  const { t } = useLocale();
  const [plugCode, setPlugCode] = useState('');
  const [scanning, setScanning] = useState(false);
  const plugField = useRef<HTMLInputElement>(null);
  const scanBox = useRef<HTMLDivElement>(null);
  const form = useRef<HTMLFormElement>(null);
  const isCoolingDown = cooldownSeconds !== null;
  const wasCoolingDown = useRef(false);

  useEffect(() => {
    if (scanning) {
      scanBox.current?.querySelector<HTMLElement>('button, input')?.focus();
    }
  }, [scanning]);

  // A hardware scanner types where the focus is, so the plug field gets it whenever it is there.
  function focusEntry() {
    const entry = plugField.current ?? form.current?.querySelector<HTMLElement>('[type="submit"]');
    if (entry != null) {
      focusQuietly(entry);
    }
  }

  function isInUse(): boolean {
    return scanning || form.current?.contains(document.activeElement) === true;
  }

  const focusEntryRef = useRef(focusEntry);
  focusEntryRef.current = focusEntry;
  const isInUseRef = useRef(isInUse);
  isInUseRef.current = isInUse;

  useEffect(() => {
    if (failure !== null || isAnotherTry) {
      focusEntryRef.current();
      plugField.current?.select();
    }
  }, [failure, isAnotherTry]);

  useEffect(() => {
    if (isCoolingDown) {
      const timer = form.current?.querySelector<HTMLElement>('.challenge-cooldown');
      if (timer != null) {
        focusQuietly(timer);
      }
    } else if (wasCoolingDown.current && !isInUseRef.current()) {
      focusEntryRef.current();
    }
    wasCoolingDown.current = isCoolingDown;
  }, [isCoolingDown]);

  function takeScannedCode(code: string) {
    setPlugCode(code.trim());
    setScanning(false);
    if (plugField.current !== null) {
      focusQuietly(plugField.current);
    }
  }

  return (
    <form
      ref={form}
      className="hud-stack"
      onSubmit={(event) => {
        event.preventDefault();
        if (!starting && !isCoolingDown) {
          onStart(plugCode.trim());
        }
      }}
    >
      {failure !== null && (
        <StatusMessage kind="error">
          <p>{t(errorMessageKey(failure))}</p>
        </StatusMessage>
      )}
      <dl className="property-list">
        <Fact term={t('hacking.target')}>{name}</Fact>
        {level !== null && <Fact term={t('hacking.level')}>{level}</Fact>}
      </dl>
      {takesPlug && (
        <>
          <p>{t('hacking.plugHelp')}</p>
          <HudField label={t('hacking.plugCode')}>
            <input
              ref={plugField}
              type="text"
              autoComplete="off"
              autoCapitalize="characters"
              spellCheck={false}
              value={plugCode}
              readOnly={starting}
              onChange={(event) => setPlugCode(event.currentTarget.value)}
              onKeyDown={(event) => {
                if (event.key === 'Enter') {
                  event.preventDefault();
                }
              }}
            />
          </HudField>
          <Unrolling shown={scanning}>
            <div ref={scanBox}>
              {scanning ? (
                <QrCapture
                  onScan={takeScannedCode}
                  codeField="none"
                  startCameraOnMount
                  {...(scanner === undefined ? {} : { scanner })}
                />
              ) : (
                <HudButton disabled={starting} onClick={() => setScanning(true)}>
                  {t('hacking.scanPlug')}
                </HudButton>
              )}
            </div>
          </Unrolling>
        </>
      )}
      {cooldownSeconds !== null && (
        <ChallengeCooldown seconds={cooldownSeconds} onOver={onCooldownOver} />
      )}
      {starting && <LoadingSign />}
      <div className="form-buttons">
        <HudButton variant="main" type="submit" disabled={isCoolingDown} aria-disabled={starting}>
          {t('hacking.startNow')}
        </HudButton>
        <HudButton onClick={onCancel}>{t('common.cancel')}</HudButton>
      </div>
    </form>
  );
}
