import type { ReactNode } from 'react';
import { useLocale } from '../i18n/LocaleProvider';

export type StatusKind = 'error' | 'warning' | 'success';

const iconPaths: Readonly<Record<StatusKind, string>> = {
  error: 'M12 2.5a9.5 9.5 0 1 0 0 19 9.5 9.5 0 0 0 0-19ZM8 8l8 8M16 8l-8 8',
  warning: 'M12 3 2 21h20L12 3ZM12 10v5M12 17.5v.5',
  success: 'M12 2.5a9.5 9.5 0 1 0 0 19 9.5 9.5 0 0 0 0-19ZM7.5 12.5l3 3 6-7',
};

/**
 * A status message in a frame edged with its status colour. Colour is never its only sign: it also shows an icon
 * and a word, "Error", "Warning", or "Done" (SPEC-53). A `word` given in their place is the message's heading.
 */
export function StatusMessage({
  kind,
  word,
  role = kind === 'error' ? 'alert' : 'status',
  children,
}: {
  readonly kind: StatusKind;
  readonly word?: string;
  readonly role?: 'alert' | 'status';
  readonly children?: ReactNode;
}) {
  const { t } = useLocale();
  return (
    <section className={`hud-status hud-status-${kind} hud-cut hud-frame`} role={role}>
      <svg
        className="hud-status-icon"
        viewBox="0 0 24 24"
        fill="none"
        stroke="currentColor"
        strokeWidth="2"
        strokeLinecap="round"
        strokeLinejoin="round"
        aria-hidden="true"
      >
        <path d={iconPaths[kind]} />
      </svg>
      <div className="hud-status-body">
        {word === undefined ? (
          <strong className="hud-status-word">{t(`status.${kind}`)}</strong>
        ) : (
          <h2 className="hud-status-word">{word}</h2>
        )}
        {children}
      </div>
    </section>
  );
}
