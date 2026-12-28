import {
  biochemistryLabRelation,
  characterProductsRelation,
  computerRelation,
  contactsRelation,
  datapadReaderRelation,
  itemIdentificationRelation,
  mailboxRelation,
  medicalAnalysisRelation,
  medicalChemistryLabRelation,
  newsFeedRelation,
  storageRelation,
  substanceIdentificationRelation,
  technicalWorkbenchRelation,
  type SirenLink,
} from '../api/siren';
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
  /** The relation the server links the feature by, and the link's address in the API. */
  readonly relation: string;
  readonly href: string;
}

/** The last part of the address of My products, which every workbench screen links too. */
export const myProductsPath = 'my-products';

/** The last part of the address of Datapads, where the Computer opens what was hacked. */
export const datapadsPath = 'datapads';

/** The features this client has a page for; the row that builds a page adds its route here. */
export const characterFeatureRoutes: readonly CharacterFeatureRoute[] = [
  { relation: mailboxRelation, path: 'mailbox' },
  { relation: newsFeedRelation, path: 'news' },
  { relation: contactsRelation, path: 'contacts' },
  { relation: storageRelation, path: 'storage' },
  { relation: datapadReaderRelation, path: datapadsPath },
  { relation: itemIdentificationRelation, path: 'identify-item' },
  { relation: substanceIdentificationRelation, path: 'identify-substance' },
  { relation: medicalAnalysisRelation, path: 'medical-analysis' },
  { relation: medicalChemistryLabRelation, path: 'medical-chemistry-lab' },
  { relation: biochemistryLabRelation, path: 'biochemistry-lab' },
  { relation: technicalWorkbenchRelation, path: 'technical-workbench' },
  { relation: characterProductsRelation, path: myProductsPath },
  { relation: computerRelation, path: 'computer' },
];

/** The address of a feature's page. */
export function characterFeaturePath(networkCode: string, path: string): string {
  return `${networkSelectionPath}/${encodeURIComponent(networkCode)}/${path}`;
}

/**
 * The features the server offers this character, in the server's order. A feature without a page in this client is
 * left out.
 */
export function readCharacterFeatures(
  links: readonly SirenLink[],
  routes: readonly CharacterFeatureRoute[],
  networkCode: string,
): readonly CharacterFeature[] {
  return links.flatMap(({ rel, title, href }) => {
    const route = routes.find(({ relation }) => rel.includes(relation));
    return route === undefined || title === undefined
      ? []
      : [
          {
            title,
            address: characterFeaturePath(networkCode, route.path),
            relation: route.relation,
            href,
          },
        ];
  });
}
