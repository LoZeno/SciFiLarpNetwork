import { useRef } from 'react';
import { focusQuietly } from '../hud/focusPanel';
import { HudButton } from '../hud/HudButton';
import { formatNumber, useLocale } from '../i18n/LocaleProvider';
import type { BenchCard } from './workbench';

/** Cards with the same input on them, which the player sees as one row with a count. */
interface BenchRow {
  readonly name: string;
  readonly isUsedUp: boolean;
  readonly cards: readonly BenchCard[];
}

/** The scanned cards, each input once with its count. Used-up cards have a row of their own, marked. */
export function BenchList({
  bench,
  disabled,
  onChange,
}: {
  readonly bench: readonly BenchCard[];
  readonly disabled: boolean;
  readonly onChange: (bench: readonly BenchCard[]) => void;
}) {
  const { t, locale } = useLocale();
  const heading = useRef<HTMLHeadingElement>(null);

  function removeOne({ cards }: BenchRow) {
    const removed = cards.at(-1);
    // The row and its button go with their last card, and the keyboard focus would be lost with them.
    if (cards.length === 1 && heading.current !== null) {
      focusQuietly(heading.current);
    }
    onChange(bench.filter((card) => card !== removed));
  }

  return (
    <section className="bench" aria-labelledby="bench-heading">
      <h3 id="bench-heading" ref={heading}>
        {t('workbenches.bench')}
      </h3>
      {bench.length === 0 ? (
        <p role="status">{t('workbenches.benchEmpty')}</p>
      ) : (
        <ul className="bench-rows">
          {rowsOf(bench).map((row) => {
            const label = row.isUsedUp ? `${row.name} (${t('workbenches.cardUsedUp')})` : row.name;
            return (
              <li key={label} className="bench-row hud-cut hud-frame hud-inset">
                <span className="bench-row-name">{row.name}</span>
                {row.isUsedUp && (
                  <strong className="bench-row-used-up">{t('workbenches.cardUsedUp')}</strong>
                )}
                <span className="bench-row-count">× {formatNumber(row.cards.length, locale)}</span>
                <HudButton
                  disabled={disabled}
                  aria-label={t('workbenches.removeOne').replace('{0}', () => label)}
                  onClick={() => removeOne(row)}
                >
                  −1
                </HudButton>
              </li>
            );
          })}
        </ul>
      )}
    </section>
  );
}

function rowsOf(bench: readonly BenchCard[]): readonly BenchRow[] {
  const rows = new Map<string, BenchRow>();
  for (const card of bench) {
    const key = `${card.isUsedUp} ${card.name}`;
    const { name, isUsedUp } = card;
    rows.set(key, { name, isUsedUp, cards: [...(rows.get(key)?.cards ?? []), card] });
  }
  return [...rows.values()];
}
