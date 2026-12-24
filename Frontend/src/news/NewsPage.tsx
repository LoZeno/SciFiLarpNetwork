import { useRef } from 'react';
import { useSearchParams } from 'react-router-dom';
import { newsFeedRelation } from '../api/siren';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { FrontLayer } from '../signedIn/FrontLayer';
import { useSignedInCharacter } from '../signedIn/signedInCharacter';
import { useLostAccess } from '../signedIn/useLostAccess';
import { HeadlineListPanel, storySearch } from './HeadlineListPanel';
import { NewsStoryView } from './NewsStoryView';
import { useNewsFeed } from './useNewsFeed';

/** The active news of the signed-in network (WEBFORM-36). */
export function NewsPage() {
  const { t } = useLocale();
  const { links, networkCode } = useSignedInCharacter();
  const opened = useRef<string | null>(null);
  opened.current ??= links.find(({ rel }) => rel.includes(newsFeedRelation))?.href ?? null;
  return opened.current === null ? (
    <StatusMessage kind="error">
      <p>{t('errors.notFound')}</p>
    </StatusMessage>
  ) : (
    <OpenNews href={opened.current} networkCode={networkCode} />
  );
}

/** The page's address keeps the open story, so a browser reload opens it again. */
function OpenNews({ href, networkCode }: { readonly href: string; readonly networkCode: string }) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const isLostAccess = useLostAccess(networkCode);
  const [search, setSearch] = useSearchParams();
  const { load, last, reload } = useNewsFeed(client, href, isLostAccess);
  const storyId = search.get('story');
  const close = () => setSearch(storySearch(null));
  return (
    <>
      <HeadlineListPanel
        feed={last}
        failure={load.state === 'failed' ? load.code : null}
        onRetry={reload}
      />
      <FrontLayer
        open={last !== null && storyId !== null}
        label={t('newsFeed.title')}
        onDismiss={close}
      >
        {last !== null && storyId !== null && (
          <NewsStoryView
            feedHref={href}
            feed={last}
            storyId={storyId}
            isLostAccess={isLostAccess}
            onRead={reload}
            // Replaces the address, so the browser's Back leads from any story to the headlines.
            onOpen={(next) => setSearch(storySearch(next), { replace: true })}
            onClose={close}
          />
        )}
      </FrontLayer>
    </>
  );
}
