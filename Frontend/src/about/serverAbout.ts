import type { ApiClient } from '../api/client';
import {
  aboutRelation,
  helpRelation,
  licenseRelation,
  sourceCodeRelation,
  type SirenEntity,
} from '../api/siren';
import { linkHref } from '../device/deviceApi';

export const aboutPath = '/about';

/** A page on the internet the About page links to. */
export interface AboutLink {
  readonly title: string;
  readonly href: string;
}

/** What the server reports about itself (WEBFORM-37). */
export interface ServerAbout {
  readonly productName: string;
  readonly version: string;
  readonly copyright: string;
  readonly license: string;
  /** Source code, user guide and licence text, in that order; a link the server did not send is left out. */
  readonly links: readonly AboutLink[];
}

const linkRelations = [sourceCodeRelation, helpRelation, licenseRelation] as const;

function stringProperty(entity: SirenEntity, name: string): string {
  const value = entity.properties?.[name];
  return typeof value === 'string' ? value : '';
}

/** Only a web page may be linked, so a link the server sends can never run script in the page. */
function isWebAddress(href: string): boolean {
  try {
    return ['http:', 'https:'].includes(new URL(href).protocol);
  } catch {
    return false;
  }
}

function readLink(entity: SirenEntity, relation: string): AboutLink | null {
  const link = entity.links?.find((candidate) => candidate.rel.includes(relation));
  return link?.title === undefined || !isWebAddress(link.href)
    ? null
    : { title: link.title, href: link.href };
}

export function readServerAbout(entity: SirenEntity): ServerAbout {
  return {
    productName: stringProperty(entity, 'productName'),
    version: stringProperty(entity, 'version'),
    copyright: stringProperty(entity, 'copyright'),
    license: stringProperty(entity, 'license'),
    links: linkRelations
      .map((relation) => readLink(entity, relation))
      .filter((link) => link !== null),
  };
}

/**
 * Loads what the server reports about itself; it needs neither a registered device nor a signed-in character.
 * `null` means the server answers but was built before the About page, so it reports nothing about itself.
 */
export async function loadServerAbout(client: ApiClient): Promise<ServerAbout | null> {
  const aboutHref = linkHref(await client.discover(), aboutRelation);
  return aboutHref === null ? null : readServerAbout(await client.getResource(aboutHref));
}
