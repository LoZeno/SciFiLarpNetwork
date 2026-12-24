import { useLayoutEffect, useRef, useState } from 'react';
import { HudButton } from '../hud/HudButton';
import { expandFromCentre, shrinkToCentre } from '../hud/noticeMotion';
import { useLocale } from '../i18n/LocaleProvider';

/**
 * A notice of the signed-in frame's bar, shown while `text` is not `null`. It opens from its centre and shrinks back
 * into it; new text takes the place of the old at once. The spoken copy is always there, because screen readers only
 * announce a change inside an element they already know.
 */
export function TopBarNotice({
  text,
  onClose,
}: {
  readonly text: string | null;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  const box = useRef<HTMLDivElement>(null);
  const [shownText, setShownText] = useState(text);
  if (text !== null && text !== shownText) {
    setShownText(text);
  }
  const isOpen = text !== null;

  useLayoutEffect(() => {
    if (box.current === null) {
      return undefined;
    }
    return isOpen
      ? expandFromCentre(box.current)
      : shrinkToCentre(box.current, () => setShownText(null));
  }, [isOpen]);

  return (
    <div className="bar-notice">
      <p className="spoken-only" role="status">
        {text}
      </p>
      {shownText !== null && (
        <div ref={box} className="bar-notice-box" inert={!isOpen}>
          <div className="bar-notice-frame hud-cut hud-frame">
            <span className="bar-notice-text" aria-hidden="true">
              {shownText}
            </span>
            <HudButton
              className="bar-notice-close"
              aria-label={t('arrivals.close')}
              onClick={onClose}
            >
              ×
            </HudButton>
          </div>
        </div>
      )}
    </div>
  );
}
