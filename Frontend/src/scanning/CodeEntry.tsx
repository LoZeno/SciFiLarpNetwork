import { useEffect, useRef, useState } from 'react';
import { LoadingSign } from '../hud/Crt';
import { focusHeading, focusQuietly } from '../hud/focusPanel';
import { HudButton } from '../hud/HudButton';
import { HudField } from '../hud/HudField';
import { StatusMessage } from '../hud/StatusMessage';
import { Unrolling } from '../hud/Unrolling';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey, type MessageKey } from '../i18n/messages';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import type { CodeField } from './codeField';
import { QrCapture } from './QrCapture';

/** How a code was entered. */
export type CodeSource = 'scan' | 'type';

/** The one way to enter a code that is shown; it takes the place of its button, and showing the other closes it. */
type Entry = 'none' | CodeSource;

/** What came of the last code: an answer, or the code of an error. */
type Outcome<Answer> = { readonly answer: Answer } | { readonly failure: string };

/**
 * Asks the server about a printed card by the QR code on it, scanned, or by its code, typed. The printed code is no
 * secret, so it stays readable. The buttons are back, with the focus, before an answer is handed over.
 */
export function CodeEntry<Answer>({
  words,
  maximumLength,
  scannerField = 'none',
  firstFailure = null,
  request,
  isLostAccess,
  valueInFailure = () => '',
  onAnswered,
}: {
  readonly words: {
    readonly scan: MessageKey;
    readonly type: MessageKey;
    readonly field: MessageKey;
    readonly submit: MessageKey;
  };
  readonly maximumLength?: number | undefined;
  /** The scanner's own text field, for a card whose QR code the typing field does not take. */
  readonly scannerField?: CodeField;
  /** The code of an error that is shown before any code is entered. */
  readonly firstFailure?: string | null;
  readonly request: (code: string, source: CodeSource) => Promise<Answer>;
  readonly isLostAccess: (code: string) => boolean;
  /** What the text of a refusal says in place of `{0}`. */
  readonly valueInFailure?: (error: unknown) => string;
  readonly onAnswered: (answer: Answer) => void;
}) {
  const { t } = useLocale();
  const [entry, setEntry] = useState<Entry>('none');
  const [typed, setTyped] = useState('');
  const [requesting, setRequesting] = useState(false);
  const [failure, setFailure] = useState(firstFailure);
  const [failureValue, setFailureValue] = useState('');
  const [outcome, setOutcome] = useState<Outcome<Answer> | null>(null);
  const scanBox = useRef<HTMLDivElement>(null);
  const typeBox = useRef<HTMLDivElement>(null);
  const lastEntry = useRef<Entry>('none');
  const onAnsweredRef = useRef(onAnswered);
  onAnsweredRef.current = onAnswered;

  // Each way of entry replaces the button that opened it, so without this the keyboard focus would be lost.
  useEffect(() => {
    if (entry === 'scan' && scanBox.current !== null) {
      focusHeading(scanBox.current);
    }
    if (entry === 'type') {
      typeBox.current?.querySelector('input')?.focus();
    }
  }, [entry]);

  useEffect(() => {
    if (outcome === null) {
      return;
    }
    const box = lastEntry.current === 'scan' ? scanBox.current : typeBox.current;
    const field = box?.querySelector('input');
    const target = field ?? box?.querySelector('button');
    if (target != null) {
      focusQuietly(target);
    }
    // A scanner that works as a keyboard then types its next code over the refused one, not after it.
    field?.select();
    if ('answer' in outcome) {
      onAnsweredRef.current(outcome.answer);
    }
  }, [outcome]);

  async function send(code: string, from: CodeSource) {
    if (requesting || code.trim().length === 0) {
      return;
    }
    lastEntry.current = from;
    setRequesting(true);
    setFailure(null);
    setOutcome(null);
    setEntry((current) => (current === 'scan' ? 'none' : current));
    try {
      const answer = await request(code, from);
      setEntry('none');
      setTyped('');
      setOutcome({ answer });
      setRequesting(false);
    } catch (error: unknown) {
      const errorCode = errorCodeOf(error);
      if (!isLostAccess(errorCode)) {
        setFailure(errorCode);
        setFailureValue(valueInFailure(error));
        setOutcome({ failure: errorCode });
        setRequesting(false);
      }
    }
  }

  return (
    <>
      {failure !== null && (
        <StatusMessage kind="error">
          <p>{t(errorMessageKey(failure)).replace('{0}', failureValue)}</p>
        </StatusMessage>
      )}
      <Unrolling shown={entry === 'scan'}>
        <div ref={scanBox}>
          {entry === 'scan' ? (
            <QrCapture
              onScan={(code) => void send(code, 'scan')}
              codeField={scannerField}
              startCameraOnMount
            />
          ) : (
            <HudButton variant="main" disabled={requesting} onClick={() => setEntry('scan')}>
              {t(words.scan)}
            </HudButton>
          )}
        </div>
      </Unrolling>
      <Unrolling shown={entry === 'type'}>
        <div ref={typeBox}>
          {entry === 'type' ? (
            <form
              className="network-sign-in-form"
              onSubmit={(event) => {
                event.preventDefault();
                void send(typed, 'type');
              }}
            >
              <HudField label={t(words.field)}>
                <input
                  type="text"
                  autoComplete="off"
                  autoCapitalize="characters"
                  spellCheck={false}
                  maxLength={maximumLength}
                  value={typed}
                  // Read-only rather than disabled, so the keyboard focus stays for the next try.
                  readOnly={requesting}
                  onChange={(event) => setTyped(event.currentTarget.value)}
                />
              </HudField>
              <HudButton
                variant="main"
                type="submit"
                disabled={requesting || typed.trim().length === 0}
              >
                {t(words.submit)}
              </HudButton>
            </form>
          ) : (
            <HudButton disabled={requesting} onClick={() => setEntry('type')}>
              {t(words.type)}
            </HudButton>
          )}
        </div>
      </Unrolling>
      {requesting && <LoadingSign />}
    </>
  );
}
