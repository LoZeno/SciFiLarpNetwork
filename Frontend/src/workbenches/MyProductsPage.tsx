import { useEffect, useRef, useState } from 'react';
import { Link, useLocation, useSearchParams } from 'react-router-dom';
import { characterProductsRelation } from '../api/siren';
import { useLoad } from '../api/useLoad';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine } from '../hud/Crt';
import { TitledPanel } from '../hud/TitledPanel';
import { formatDateTime, formatNumber, useLocale } from '../i18n/LocaleProvider';
import { isMessageKey, type MessageKey } from '../i18n/messages';
import { characterLink } from '../networks/characterSession';
import { LoadFailure } from '../networks/PlayerShell';
import { useSignedInCharacter } from '../signedIn/signedInCharacter';
import { useLostAccess } from '../signedIn/useLostAccess';
import {
  loadProductPage,
  productSearch,
  readMyProductsState,
  readProductPlace,
  type CharacterProduct,
  type ProductPage,
  type ProductPlace,
  type ProductState,
} from './characterProducts';

const stateTexts: Readonly<Record<ProductState, MessageKey>> = {
  waiting: 'workbenches.stateWaiting',
  printed: 'workbenches.statePrinted',
  handedOver: 'workbenches.stateHandedOver',
  cancelled: 'workbenches.stateCancelled',
};

/**
 * What the character made at every workbench, with the codes to collect it (WEBFORM-23). It needs no workbench. The
 * session links it only while there is something to collect; a workbench passes its address on, so the products
 * already collected stay in reach.
 */
export function MyProductsPage() {
  const { t } = useLocale();
  const { state } = useLocation();
  const character = useSignedInCharacter();
  const linked = characterLink(character, characterProductsRelation) ?? readMyProductsState(state);
  const opened = useRef(linked);
  opened.current ??= linked;
  const [search, setSearch] = useSearchParams();
  const place = readProductPlace(search);

  return (
    <TitledPanel title={t('workbenches.myProducts')} className="mailbox-panel list-panel">
      {opened.current === null ? (
        <p role="status">{t('workbenches.noProducts')}</p>
      ) : (
        <>
          <label className="products-show-all">
            <input
              type="checkbox"
              checked={place.includesAll}
              onChange={(event) =>
                setSearch(
                  productSearch({ includesAll: event.currentTarget.checked, pageNumber: 1 }),
                  { state },
                )
              }
            />
            <span>{t('workbenches.showAll')}</span>
          </label>
          <ProductList
            key={productSearch(place)}
            href={opened.current}
            networkCode={character.networkCode}
            place={place}
            onPastEnd={(pageNumber) =>
              setSearch(productSearch({ ...place, pageNumber }), { replace: true, state })
            }
          />
        </>
      )}
    </TitledPanel>
  );
}

function ProductList({
  href,
  networkCode,
  place,
  onPastEnd,
}: {
  readonly href: string;
  readonly networkCode: string;
  readonly place: ProductPlace;
  /** Receives the last page there is, when the page asked for comes after it. */
  readonly onPastEnd: (lastPage: number) => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const isLostAccess = useLostAccess(networkCode);
  const [attempt, setAttempt] = useState(0);
  const load = useLoad(() => loadProductPage(client, href, place), attempt);
  const failedCode = load.state === 'failed' ? load.code : null;
  const lastPage = load.state === 'loaded' ? Math.max(1, load.value.pageCount) : null;
  const latest = useRef({ isLostAccess, onPastEnd });
  latest.current = { isLostAccess, onPastEnd };

  useEffect(() => {
    if (failedCode !== null) {
      latest.current.isLostAccess(failedCode);
    }
  }, [failedCode]);

  useEffect(() => {
    if (lastPage !== null && place.pageNumber > lastPage) {
      latest.current.onPastEnd(lastPage);
    }
  }, [lastPage, place.pageNumber]);

  if (load.state === 'failed') {
    return <LoadFailure code={load.code} onRetry={() => setAttempt((count) => count + 1)} />;
  }
  if (load.state === 'loading') {
    return <LoadingLine />;
  }
  const { products } = load.value;
  return (
    <>
      {products.length === 0 ? (
        <p role="status">
          {t(place.includesAll ? 'workbenches.noProductsAtAll' : 'workbenches.noProducts')}
        </p>
      ) : (
        <ul className="mailbox-list hud-arrivals" aria-label={t('workbenches.myProducts')}>
          {products.map((product) => (
            <li key={`${product.madeAtUtc} ${product.pickupCode}`}>
              <ProductRow product={product} showsState={place.includesAll} />
            </li>
          ))}
        </ul>
      )}
      <Paging place={place} page={load.value} />
    </>
  );
}

function ProductRow({
  product: { name, workbench, pickupCode, state, madeAtUtc },
  showsState,
}: {
  readonly product: CharacterProduct;
  readonly showsState: boolean;
}) {
  const { t, locale } = useLocale();
  const workbenchKey = `workbenches.${workbench}`;
  return (
    <div className="product-row hud-cut hud-frame hud-inset">
      <span className="product-row-heading">
        <span className="product-row-name">{name}</span>
        {showsState && <span className="product-row-state">{t(stateTexts[state])}</span>}
      </span>
      <span>
        {t('workbenches.pickupCode')}: <strong className="pickup-code">{pickupCode}</strong>
      </span>
      <span className="mailbox-row-details">
        {isMessageKey(workbenchKey) && <span>{t(workbenchKey)}</span>}
        <time dateTime={madeAtUtc}>{formatDateTime(new Date(madeAtUtc), locale)}</time>
      </span>
    </div>
  );
}

function Paging({ place, page }: { readonly place: ProductPlace; readonly page: ProductPage }) {
  const { t, locale } = useLocale();
  const { state } = useLocation();
  if (!page.hasPrevious && !page.hasNext) {
    return null;
  }
  const link = (pageNumber: number, text: MessageKey) => (
    <span className="hud-glow">
      <Link
        className="button button-secondary"
        to={productSearch({ ...place, pageNumber })}
        state={state}
      >
        {t(text)}
      </Link>
    </span>
  );
  return (
    <nav className="mailbox-paging" aria-label={t('mailbox.paging')}>
      {page.hasPrevious && link(page.pageNumber - 1, 'mailbox.previousPage')}
      <span>
        {t('mailbox.pageOf')
          .replace('{0}', formatNumber(page.pageNumber, locale))
          .replace('{1}', formatNumber(page.pageCount, locale))}
      </span>
      {page.hasNext && link(page.pageNumber + 1, 'mailbox.nextPage')}
    </nav>
  );
}
