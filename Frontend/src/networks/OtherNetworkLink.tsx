import { Link } from 'react-router-dom';
import { useLocale } from '../i18n/LocaleProvider';
import { networkSelectionPath } from './deviceNetworks';

export function OtherNetworkLink() {
  const { t } = useLocale();
  return (
    <Link className="hud-link" to={networkSelectionPath}>
      {t('networkSignIn.otherNetwork')}
    </Link>
  );
}
