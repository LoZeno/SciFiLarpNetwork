import { useEffect, useRef, useState, type ReactNode } from 'react';
import { focusHeading } from '../hud/focusPanel';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { formatDate, formatNumber, useLocale } from '../i18n/LocaleProvider';
import type { IdentifiedItem } from './itemIdentification';

/** What the player learns of an item. A picture that cannot be loaded is left out. */
export function IdentifiedItemPanel({
  item,
  onScanAnother,
}: {
  readonly item: IdentifiedItem;
  readonly onScanAnother: () => void;
}) {
  const { t, locale } = useLocale();
  const [hasPicture, setHasPicture] = useState(item.pictureAddress !== null);
  const box = useRef<HTMLDivElement>(null);

  // The panel replaces the scanner, so without this the keyboard focus would be lost.
  useEffect(() => {
    if (box.current !== null) {
      focusHeading(box.current);
    }
  }, []);

  return (
    <div ref={box}>
      <TitledPanel title={item.name} className="network-panel">
        {item.isUsedUp && (
          <StatusMessage kind="warning">
            <p>{t('itemIdentification.usedUp')}</p>
          </StatusMessage>
        )}
        {hasPicture && item.pictureAddress !== null && (
          <img
            className="content-picture"
            src={item.pictureAddress}
            alt={item.name}
            onError={() => setHasPicture(false)}
          />
        )}
        <dl className="property-list">
          <Fact term={t('items.type')}>{item.typeName}</Fact>
          {item.description !== null && (
            <Fact term={t('items.description')}>{item.description}</Fact>
          )}
          {item.effect !== null && <Fact term={t('items.effect')}>{item.effect}</Fact>}
          {item.charges !== null && (
            <Fact term={t('items.charges')}>{formatNumber(item.charges, locale)}</Fact>
          )}
          {item.expiresOn !== null && (
            <Fact term={t('items.expiresOn')}>
              <time dateTime={item.expiresOn}>{formatDate(localDay(item.expiresOn), locale)}</time>
            </Fact>
          )}
        </dl>
        <div className="form-buttons">
          <HudButton variant="main" onClick={onScanAnother}>
            {t('itemIdentification.scanAnother')}
          </HudButton>
        </div>
      </TitledPanel>
    </div>
  );
}

function Fact({ term, children }: { readonly term: string; readonly children: ReactNode }) {
  return (
    <div className="property-row">
      <dt>{term}</dt>
      <dd>{children}</dd>
    </div>
  );
}

/** Midnight of the day on this device: a date alone is read as UTC, which is the day before west of Greenwich. */
function localDay(date: string): Date {
  return new Date(`${date}T00:00:00`);
}
