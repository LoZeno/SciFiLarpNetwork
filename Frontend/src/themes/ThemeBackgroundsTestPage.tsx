import { useState } from 'react';
import { useLocale } from '../i18n/LocaleProvider';
import { NetworkBackground } from './NetworkBackground';
import { defaultNetworkThemeName, networkThemes } from './networkThemes';

export function ThemeBackgroundsTestPage() {
  const { t } = useLocale();
  const [themeName, setThemeName] = useState(defaultNetworkThemeName);

  return (
    <NetworkBackground theme={themeName}>
      <main className="theme-backgrounds-test">
        <label className="field">
          <span>{t('networks.theme')}</span>
          <select value={themeName} onChange={(event) => setThemeName(event.target.value)}>
            {networkThemes.map((theme) => (
              <option key={theme.name} value={theme.name}>
                {t(`networks.theme.${theme.name}`)}
              </option>
            ))}
          </select>
        </label>
        <p className="theme-backgrounds-test-name">{t('themes.sampleNetworkName')}</p>
        <button className="button button-primary" type="button">
          {t('themes.sampleButton')}
        </button>
      </main>
    </NetworkBackground>
  );
}
