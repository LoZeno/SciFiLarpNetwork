import { Link } from 'react-router-dom';
import { useLocale } from '../i18n/LocaleProvider';
import { aboutPath } from './serverAbout';

/** The way to the About page from the bar of every player screen (WEBFORM-37). */
export function AboutLink() {
  const { t } = useLocale();
  return (
    <Link className="hud-link about-link" to={aboutPath}>
      {t('about.title')}
    </Link>
  );
}
