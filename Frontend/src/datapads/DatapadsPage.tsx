import { useRef, useState } from 'react';
import { ApiError, type ApiClient } from '../api/client';
import { ClientRequests } from '../api/clientRequests';
import { datapadReaderRelation, storageRelation } from '../api/siren';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { useSessionState } from '../signedIn/sessionMemory';
import { useSignedInCharacter } from '../signedIn/signedInCharacter';
import { useLostAccess } from '../signedIn/useLostAccess';
import { closeStorageRequest, loadStorage } from '../storage/storage';
import { AccessCodePanel } from './AccessCodePanel';
import { datapadNoLongerWorksCode, type OpenedDatapad } from './datapads';
import { firstView, OpenedDatapadPanel, type OpenedDatapadView } from './OpenedDatapadPanel';

/** Datapads, opened by scanning their card or by typing its access code (WEBFORM-17, WEBFORM-18). */
export function DatapadsPage() {
  const { t } = useLocale();
  const { links, networkCode } = useSignedInCharacter();
  const hrefOf = (relation: string) => links.find(({ rel }) => rel.includes(relation))?.href;
  const reader = useRef(hrefOf(datapadReaderRelation));
  reader.current ??= hrefOf(datapadReaderRelation);
  return reader.current === undefined ? (
    <StatusMessage kind="error">
      <p>{t('errors.notFound')}</p>
    </StatusMessage>
  ) : (
    <Datapads
      readerHref={reader.current}
      storageHref={hrefOf(storageRelation) ?? null}
      networkCode={networkCode}
    />
  );
}

/**
 * Client request ids of saved copies, in the session's memory like the open datapad, so a save whose answer was lost
 * is still the same save after the player visits another page. The Storage is read only when such a save has to be
 * settled.
 */
function useCopyRequests(client: ApiClient, storageHref: string | null): ClientRequests {
  const [copies] = useSessionState('datapads.copyRequests', () => {
    const storage = { href: storageHref };
    const requests = new ClientRequests(
      (action, values) => client.submitAction(action, values, { mayGiveUp: true }),
      async (kind, requestId) => {
        if (storage.href === null) {
          throw new ApiError(500, 'errors.requestFailed');
        }
        const { close } = await loadStorage(client, storage.href);
        return closeStorageRequest(client, close, kind, requestId);
      },
    );
    return { storage, requests };
  });
  copies.storage.href = storageHref ?? copies.storage.href;
  return copies.requests;
}

/** The open datapad stays open for the session, so the player finds it again after visiting another page. */
function Datapads({
  readerHref,
  storageHref,
  networkCode,
}: {
  readonly readerHref: string;
  readonly storageHref: string | null;
  readonly networkCode: string;
}) {
  const client = useDeviceApiClient();
  const isLostAccess = useLostAccess(networkCode);
  const requests = useCopyRequests(client, storageHref);
  const [view, setView] = useSessionState<OpenedDatapadView | null>('datapads.opened', () => null);
  const [answered, setAnswered] = useState<OpenedDatapad | null>(null);
  const [hasStopped, setHasStopped] = useState(false);

  function isHandled(code: string): boolean {
    if (code === datapadNoLongerWorksCode) {
      setHasStopped(true);
      setView(null);
      return true;
    }
    return isLostAccess(code);
  }

  return view === null ? (
    <AccessCodePanel
      readerHref={readerHref}
      hasStopped={hasStopped}
      isLostAccess={isLostAccess}
      onOpened={(datapad) => {
        setAnswered(datapad);
        setHasStopped(false);
        setView(firstView(datapad.href));
      }}
    />
  ) : (
    <OpenedDatapadPanel
      key={view.href}
      view={view}
      answered={answered?.href === view.href ? answered : null}
      requests={requests}
      isHandled={isHandled}
      onView={(change) => setView((current) => (current === null ? null : change(current)))}
      onClose={() => setView(null)}
    />
  );
}
