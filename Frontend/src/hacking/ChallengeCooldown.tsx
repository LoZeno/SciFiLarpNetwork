import { useLocale } from '../i18n/LocaleProvider';
import { durationText } from '../i18n/durationText';
import { useCountdown } from './useCountdown';

/** The wait before the next try on a target, counted down from the seconds the server gave. */
export function ChallengeCooldown({
  seconds,
  onOver,
}: {
  readonly seconds: number;
  readonly onOver: () => void;
}) {
  const { t } = useLocale();
  const secondsLeft = useCountdown(seconds, true, onOver);
  return (
    <p className="challenge-cooldown" role="timer">
      {t('hacking.cooldown').replace('{0}', durationText(t, secondsLeft))}
    </p>
  );
}
