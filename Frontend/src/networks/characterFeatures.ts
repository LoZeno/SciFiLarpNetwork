import { contactsRelation, storageRelation, type SirenLink } from '../api/siren';
import { networkSelectionPath } from './deviceNetworks';

/** The page of a feature the server links on the character session by its relation. */
export interface CharacterFeatureRoute {
  readonly relation: string;
  /** The last part of the page's address, after `/networks/{code}/`. */
  readonly path: string;
}

/** A feature the signed-in character may open, with its name in the player's language. */
export interface CharacterFeature {
  readonly title: string;
  readonly address: string;
}

/** The features this client has a page for; the row that builds a page adds its route here. */
export const characterFeatureRoutes: readonly CharacterFeatureRoute[] = [
  { relation: contactsRelation, path: 'contacts' },
  { relation: storageRelation, path: 'storage' },
];

/**
 * The features the server offers this character, in the server's order. A feature without a page in this client is
 * left out.
 */
export function readCharacterFeatures(
  links: readonly SirenLink[],
  routes: readonly CharacterFeatureRoute[],
  networkCode: string,
): readonly CharacterFeature[] {
  const networkPath = `${networkSelectionPath}/${encodeURIComponent(networkCode)}`;
  return links.flatMap(({ rel, title }) => {
    const route = routes.find(({ relation }) => rel.includes(relation));
    return route === undefined || title === undefined
      ? []
      : [{ title, address: `${networkPath}/${route.path}` }];
  });
}
