import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { useRemoteBreachEnded } from './remoteNetworks';

/** Says why the hacker is back, when a remote breach ended without **Leave** (SPEC-50). */
export function RemoteBreachEnded() {
  const { t } = useLocale();
  const [hasEnded, setHasEnded] = useRemoteBreachEnded();
  return hasEnded ? (
    <StatusMessage kind="warning">
      <p>{t('errors.breachEnded')}</p>
      <HudButton onClick={() => setHasEnded(false)}>{t('common.close')}</HudButton>
    </StatusMessage>
  ) : null;
}
