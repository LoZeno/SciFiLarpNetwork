import { HudFieldFrame } from '../hud/HudField';
import { useLocale } from '../i18n/LocaleProvider';
import { isLocale } from '../i18n/messages';

export function LanguageSelector() {
  const { locale, setLocale, t } = useLocale();

  return (
    <label className="language-picker">
      <span>{t('common.language')}</span>
      <HudFieldFrame>
        <select
          aria-label={t('common.language')}
          value={locale}
          onChange={(event) => {
            const nextLocale = event.currentTarget.value;
            if (isLocale(nextLocale)) {
              setLocale(nextLocale);
            }
          }}
        >
          <option value="en">{t('language.english')}</option>
          <option value="it">{t('language.italian')}</option>
        </select>
      </HudFieldFrame>
    </label>
  );
}
