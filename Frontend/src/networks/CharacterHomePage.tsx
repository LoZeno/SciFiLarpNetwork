import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import type { SignedInCharacter } from './characterSession';
import { SignedInPage } from './SignedInPage';

/**
 * Where a signed-in character lands, in the network's look. Until the character home (WEBFORM-38) is delivered, it
 * shows who is signed in and says the home is not ready yet.
 */
export function CharacterHomePage() {
  return <SignedInPage>{(character) => <CharacterPanel character={character} />}</SignedInPage>;
}

function CharacterPanel({ character }: { readonly character: SignedInCharacter }) {
  const { t } = useLocale();
  return (
    <TitledPanel
      title={character.title === null ? character.name : `${character.title} ${character.name}`}
      className="network-panel"
    >
      <p role="status">{t('characterHome.notReady')}</p>
    </TitledPanel>
  );
}
