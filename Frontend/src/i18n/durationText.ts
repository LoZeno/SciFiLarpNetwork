/** Writes a time in minutes and seconds, such as `1 min 30 s`, leaving out a part that is zero. */
export function durationText(t: (key: string) => string, seconds: number): string {
  const minutes = String(Math.floor(seconds / 60));
  const rest = String(seconds % 60);
  if (seconds < 60) {
    return t('gameSettings.seconds').replace('{0}', rest);
  }
  return rest === '0'
    ? t('gameSettings.minutes').replace('{0}', minutes)
    : t('gameSettings.minutesAndSeconds').replace('{0}', minutes).replace('{1}', rest);
}
