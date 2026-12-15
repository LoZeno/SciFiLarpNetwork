import { Link } from 'react-router-dom';
import { deviceRegistrationPath } from '../device/deviceApi';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';

/** Tells a player that every network of this device is disabled, and where the device's registration is shown. */
export function NoNetworks() {
  const { t } = useLocale();
  return (
    <StatusMessage kind="warning">
      <p>{t('networkSelection.noNetworks')}</p>
      <Link className="hud-link" to={deviceRegistrationPath}>
        {t('networkSelection.openRegistration')}
      </Link>
    </StatusMessage>
  );
}
