import { useEffect, useRef, useState } from 'react';
import { itemIdentificationRelation } from '../api/siren';
import { useLoad } from '../api/useLoad';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { useSignedInCharacter } from '../signedIn/signedInCharacter';
import { useLostAccess } from '../signedIn/useLostAccess';
import { IdentifiedItemPanel } from './IdentifiedItemPanel';
import { loadIdentification, type IdentifiedItem } from './itemIdentification';
import { ItemScanPanel } from './ItemScanPanel';

/** Identify item: scans an item card and shows the item, for every signed-in character (WEBFORM-19). */
export function IdentifyItemPage() {
  const { t } = useLocale();
  const { links, networkCode } = useSignedInCharacter();
  const linked = links.find(({ rel }) => rel.includes(itemIdentificationRelation))?.href;
  const href = useRef(linked);
  href.current ??= linked;
  return href.current === undefined ? (
    <StatusMessage kind="error">
      <p>{t('errors.notFound')}</p>
    </StatusMessage>
  ) : (
    <ItemIdentification href={href.current} networkCode={networkCode} />
  );
}

/**
 * The item takes the place of the scanner, so an item is never shown beside the outcome of another card. The action is
 * loaded once: loading it again for the next card would show the whole page again and take the focus off the scanner.
 */
function ItemIdentification({
  href,
  networkCode,
}: {
  readonly href: string;
  readonly networkCode: string;
}) {
  const isLostAccess = useLostAccess(networkCode);
  const client = useDeviceApiClient();
  const [attempt, setAttempt] = useState(0);
  const load = useLoad(() => loadIdentification(client, href), attempt);
  const failedCode = load.state === 'failed' ? load.code : null;
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;

  useEffect(() => {
    if (failedCode !== null) {
      isLostAccessRef.current(failedCode);
    }
  }, [failedCode]);

  const [item, setItem] = useState<IdentifiedItem | null>(null);
  const [scansAnother, setScansAnother] = useState(false);
  return item === null ? (
    <ItemScanPanel
      load={load}
      onRetry={() => setAttempt((count) => count + 1)}
      startsScanning={scansAnother}
      isLostAccess={isLostAccess}
      onIdentified={setItem}
    />
  ) : (
    <IdentifiedItemPanel
      item={item}
      onScanAnother={() => {
        setScansAnother(true);
        setItem(null);
      }}
    />
  );
}
