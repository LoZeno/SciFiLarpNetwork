import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { isMessageKey } from '../i18n/messages';
import { isSignInRefusal } from './characterSession';

/** Refusals share one heading, which is also the status word, and say why underneath, so organizers can help. */
export function SignInFailure({ code }: { readonly code: string }) {
  const { t } = useLocale();
  if (!isSignInRefusal(code)) {
    return (
      <StatusMessage kind="error">
        <p>{t(isMessageKey(code) ? code : 'errors.requestFailed')}</p>
      </StatusMessage>
    );
  }

  return (
    <StatusMessage kind="error" word={t('networkSignIn.refused')}>
      <p>{t(code)}</p>
    </StatusMessage>
  );
}
