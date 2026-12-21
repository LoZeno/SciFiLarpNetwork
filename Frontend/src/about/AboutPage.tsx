import { useEffect, useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { characterHomePath, type SignedInCharacter } from '../networks/characterSession';
import { networkSelectionPath } from '../networks/deviceNetworks';
import { LoadFailure, LoadingPanel } from '../networks/PlayerShell';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { useSignedInCharacterIfAny } from '../signedIn/signedInCharacter';
import { clientVersion as builtClientVersion } from './clientVersion';
import { loadServerAbout, type ServerAbout } from './serverAbout';

type ServerAboutLoad =
  | { readonly state: 'loading' }
  | { readonly state: 'loaded'; readonly about: ServerAbout }
  | { readonly state: 'beforeAbout' }
  | { readonly state: 'failed'; readonly code: string };

function useServerAbout(attempt: number): ServerAboutLoad {
  const client = useDeviceApiClient();
  const [load, setLoad] = useState<ServerAboutLoad>({ state: 'loading' });

  useEffect(() => {
    let active = true;
    setLoad({ state: 'loading' });
    void loadServerAbout(client)
      .then((about) => {
        if (active) {
          setLoad(about === null ? { state: 'beforeAbout' } : { state: 'loaded', about });
        }
      })
      .catch((error: unknown) => {
        if (active) {
          setLoad({ state: 'failed', code: errorCodeOf(error) });
        }
      });

    return () => {
      active = false;
    };
  }, [attempt, client]);

  return load;
}

/** Goes back to the screen that opened the page, or to the player's first screen when the page was opened directly. */
function useGoBack(character: SignedInCharacter | null) {
  const navigate = useNavigate();
  const location = useLocation();
  return () => {
    if (location.key === 'default') {
      void navigate(
        character === null ? networkSelectionPath : characterHomePath(character.networkCode),
      );
    } else {
      void navigate(-1);
    }
  };
}

/**
 * The product name, the web client's and the server's versions, copyright and licence, and links to the source code,
 * user guide and licence text (WEBFORM-37). Anyone may open it, on any device, signed in or not; only the frame around
 * it differs (SPEC-58).
 *
 * @param clientVersion The web client's version; stories and tests set it to show a version mismatch.
 */
export function AboutPage({
  clientVersion = builtClientVersion,
}: {
  readonly clientVersion?: string;
}) {
  const { t } = useLocale();
  const [attempt, setAttempt] = useState(0);
  const load = useServerAbout(attempt);
  const character = useSignedInCharacterIfAny();
  const goBack = useGoBack(character);
  const about = load.state === 'loaded' ? load.about : null;

  return (
    <TitledPanel
      title={t('about.title')}
      headingLevel={character === null ? 1 : 2}
      className="about"
    >
      <dl className="property-list">
        <Fact term={t('about.product')} value={about?.productName || t('app.name')} />
        <Fact term={t('about.clientVersion')} value={clientVersion} />
        {about !== null && <ServerFacts about={about} />}
        {load.state === 'beforeAbout' && (
          <Fact term={t('about.serverVersion')} value={t('about.serverVersionUnknown')} />
        )}
      </dl>
      {load.state === 'loading' && <LoadingPanel />}
      {load.state === 'failed' && (
        <LoadFailure
          code={load.code === 'errors.requestFailed' ? 'about.serverUnavailable' : load.code}
          onRetry={() => setAttempt((count) => count + 1)}
        />
      )}
      {about !== null && about.version !== clientVersion && (
        <StatusMessage kind="warning">
          <p>{t('about.versionMismatch')}</p>
        </StatusMessage>
      )}
      {load.state === 'beforeAbout' && (
        <StatusMessage kind="warning">
          <p>{t('about.serverOlder')}</p>
        </StatusMessage>
      )}
      {about !== null && about.links.length > 0 && <AboutLinks about={about} />}
      <div className="about-actions">
        <HudButton onClick={goBack}>{t('common.back')}</HudButton>
      </div>
    </TitledPanel>
  );
}

function Fact({ term, value }: { readonly term: string; readonly value: string }) {
  return (
    <div className="property-row">
      <dt>{term}</dt>
      <dd>{value}</dd>
    </div>
  );
}

function ServerFacts({ about }: { readonly about: ServerAbout }) {
  const { t } = useLocale();
  return (
    <>
      <Fact term={t('about.serverVersion')} value={about.version} />
      <Fact term={t('about.copyright')} value={about.copyright} />
      <Fact term={t('about.licence')} value={about.license} />
    </>
  );
}

function AboutLinks({ about }: { readonly about: ServerAbout }) {
  const { t } = useLocale();
  return (
    <section className="about-links" aria-labelledby="about-links-heading">
      <h2 id="about-links-heading">{t('about.links')}</h2>
      <p>{t('about.linksNeedInternet')}</p>
      <ul>
        {about.links.map(({ title, href }) => (
          <li key={href}>
            <a className="hud-link" href={href} target="_blank" rel="noreferrer">
              {title}
            </a>
          </li>
        ))}
      </ul>
    </section>
  );
}
