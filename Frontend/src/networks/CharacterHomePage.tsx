import { Link } from 'react-router-dom';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import {
  characterFeatureRoutes,
  readCharacterFeatures,
  type CharacterFeature,
  type CharacterFeatureRoute,
} from './characterFeatures';
import type { SignedInCharacter } from './characterSession';
import { SignedInPage } from './SignedInPage';

/**
 * Where a signed-in character lands, in the network's look: who is signed in, and the features the server lets the
 * character open (WEBFORM-38).
 */
export function CharacterHomePage({
  featureRoutes = characterFeatureRoutes,
}: {
  readonly featureRoutes?: readonly CharacterFeatureRoute[];
}) {
  return (
    <SignedInPage>
      {(character) => (
        <CharacterPanel
          character={character}
          features={readCharacterFeatures(character.links, featureRoutes, character.networkCode)}
        />
      )}
    </SignedInPage>
  );
}

function CharacterPanel({
  character,
  features,
}: {
  readonly character: SignedInCharacter;
  readonly features: readonly CharacterFeature[];
}) {
  const { t } = useLocale();
  return (
    <TitledPanel
      title={character.title === null ? character.name : `${character.title} ${character.name}`}
      className="character-home"
    >
      {character.inboxAddress !== null && (
        <p>
          {t('characterHome.inboxAddress')}:{' '}
          <span className="inbox-address">{character.inboxAddress}</span>
        </p>
      )}
      {features.length === 0 ? (
        <p role="status">{t('characterHome.noFeatures')}</p>
      ) : (
        <FeatureMenu features={features} />
      )}
    </TitledPanel>
  );
}

function FeatureMenu({ features }: { readonly features: readonly CharacterFeature[] }) {
  const { t } = useLocale();
  return (
    <nav className="feature-menu" aria-label={t('characterHome.features')}>
      <ul className="feature-tiles">
        {features.map(({ title, address }) => (
          <li key={address} className="hud-glow">
            <Link className="button button-secondary feature-tile" to={address}>
              {title}
            </Link>
          </li>
        ))}
      </ul>
    </nav>
  );
}
