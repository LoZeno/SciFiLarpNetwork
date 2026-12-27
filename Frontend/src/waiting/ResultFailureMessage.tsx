import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { LoadFailure } from '../networks/PlayerShell';

/** Why a result could not be read; a refusal is final, after anything else the player may ask again. */
export interface ResultFailure {
  readonly code: string;
  readonly isFinal: boolean;
}

export function ResultFailureMessage({
  failure: { code, isFinal },
  onAskAgain,
}: {
  readonly failure: ResultFailure;
  readonly onAskAgain: () => void;
}) {
  const { t } = useLocale();
  return isFinal ? (
    <StatusMessage kind="error">
      <p>{t(errorMessageKey(code))}</p>
    </StatusMessage>
  ) : (
    <LoadFailure code={code} onRetry={onAskAgain} />
  );
}
