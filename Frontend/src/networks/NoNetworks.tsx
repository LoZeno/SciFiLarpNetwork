import { Link } from 'react-router-dom';
import { deviceRegistrationPath } from '../device/deviceApi';
import { useLocale } from '../i18n/LocaleProvider';

/** Tells a player that every network of this device is disabled, and where the device's registration is shown. */
export function NoNetworks() {
  const { t } = useLocale();
  return (
    <section className="notice network-empty" role="status">
      <p>{t('networkSelection.noNetworks')}</p>
      <Link to={deviceRegistrationPath}>{t('networkSelection.openRegistration')}</Link>
    </section>
  );
}
