import { Link } from 'react-router-dom';
import { mailboxRelation, newsFeedRelation } from '../api/siren';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { MailboxTileText } from '../mailbox/MailboxTileText';
import { NewsTileText } from '../news/NewsTileText';
import { useSignedInCharacter } from '../signedIn/signedInCharacter';
import {
  characterFeatureRoutes,
  readCharacterFeatures,
  type CharacterFeature,
  type CharacterFeatureRoute,
} from './characterFeatures';

/** Where a signed-in character lands: who is signed in, and the features the server lets the character open (WEBFORM-38). */
export function CharacterHomePage({
  featureRoutes = characterFeatureRoutes,
}: {
  readonly featureRoutes?: readonly CharacterFeatureRoute[];
}) {
  const { t } = useLocale();
  const character = useSignedInCharacter();
  const features = readCharacterFeatures(character.links, featureRoutes, character.networkCode);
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
      <ul className="feature-tiles hud-arrivals">
        {features.map(({ title, address, relation, href }) => (
          <li key={address} className="hud-glow">
            <Link className="button button-secondary feature-tile" to={address}>
              <TileText relation={relation} title={title} href={href} />
            </Link>
          </li>
        ))}
      </ul>
    </nav>
  );
}

/** An area that can have something unread says how much beside its name. */
function TileText({
  relation,
  title,
  href,
}: Pick<CharacterFeature, 'relation' | 'title' | 'href'>) {
  switch (relation) {
    case mailboxRelation:
      return <MailboxTileText title={title} href={href} />;
    case newsFeedRelation:
      return <NewsTileText title={title} href={href} />;
    default:
      return title;
  }
}
