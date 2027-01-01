import {
  aboutRelation,
  backgroundImageRelation,
  characterSessionRelation,
  deviceRegistrationRelation,
  deviceRelation,
  hackingChallengesRelation,
  hackingSessionRelation,
  helpRelation,
  latestVersionRelation,
  licenseRelation,
  liveUpdatesRelation,
  sirenMediaType,
  sourceCodeRelation,
} from '../../src/api/siren';
import { isLocale, translate, type Locale, type MessageKey } from '../../src/i18n/messages';

/** The language a request asks for, as the server reads `Accept-Language`; English when it asks for neither. */
export function requestLocale(acceptLanguage: string | null): Locale {
  const language = acceptLanguage?.split(/[-,;]/, 1)[0]?.trim();
  return isLocale(language) ? language : 'en';
}

/**
 * The player API's Siren resources as the backend sends them, shared by the stories' MSW handlers and the page
 * tests' fetch stub, so both fakes change together when the API does.
 */

/** The relation of a device's network entities; the client reads them by their properties, not by it. */
const networkRelation = 'urn:scifilarnetwork:rels:network';

export const apiRootPath = '/api';
export const apiVersionPath = '/api/v1';
export const devicePath = '/api/v1/device';
export const registrationPath = '/api/v1/device/registration';
export const networksPath = '/api/v1/device/networks';
export const sessionPath = '/api/v1/device/character-session';
export const hackingSessionPath = '/api/v1/device/hacking-session';
export const breachPath = '/api/v1/device/breach';
export const livePath = '/api/v1/device/live';
export const aboutApiPath = '/api/v1/about';

/** The sample release the fake server reports; stories and tests pass another web client version to show a mismatch. */
export const sampleServerVersion = '0.1.0+cb68800';
const repositoryUrl = 'https://github.com/LoZeno/SciFiLarpNetwork';

export interface SirenNetwork {
  readonly networkId: string;
  readonly code: string;
  readonly name: string;
  readonly theme: string;
  /** The network's uploaded background image; absent when it uses its theme's background. */
  readonly backgroundImageHref?: string;
}

export interface SirenCharacterSession {
  /** The session's own id; every session has the same one when absent. */
  readonly sessionId?: string;
  readonly title: string | null;
  readonly name: string;
  readonly inboxAddress?: string;
  readonly networkCode: string;
  /** The features the character may open; none when absent. */
  readonly features?: readonly SirenFeature[];
}

export interface SirenFeature {
  readonly relation: string;
  readonly title: string;
  /** A made-up address when absent. */
  readonly href?: string;
}

export function sirenResponse(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': sirenMediaType },
  });
}

/** A refusal: the HTTP status and the stable error code in a Siren error entity, with what it names, if anything. */
export function errorResponse(
  status: number,
  code: string,
  errors?: Readonly<Record<string, readonly string[]>>,
): Response {
  return sirenResponse(
    { class: ['error'], properties: { code, ...(errors === undefined ? {} : { errors }) } },
    status,
  );
}

export const apiRoot = {
  class: ['api'],
  links: [{ rel: [latestVersionRelation], href: apiVersionPath }],
};

export const versionRoot = {
  class: ['api', 'version'],
  properties: { version: 'v1' },
  links: [
    { rel: ['self'], href: apiVersionPath },
    { rel: [deviceRelation], href: devicePath },
    { rel: [deviceRegistrationRelation], href: registrationPath },
    { rel: [aboutRelation], href: aboutApiPath },
  ],
};

/** The version root of a server built before the About page (WEBFORM-37), which has no About link. */
export const versionRootBeforeAbout = {
  ...versionRoot,
  links: versionRoot.links.filter((link) => !link.rel.includes(aboutRelation)),
};

/** What the server reports about itself, with its links titled in `locale`, as the server titles them. */
export function aboutResource(version: string = sampleServerVersion, locale: Locale = 'en') {
  const title = (key: MessageKey) => translate(locale, key);
  return {
    class: ['about'],
    properties: {
      productName: 'Sci-Fi LARP Network',
      version,
      copyright: '© 2026 Luca "Lo Zeno" Zenari',
      license: 'GPL-3.0-or-later',
    },
    links: [
      { rel: ['self'], href: aboutApiPath },
      { rel: ['up'], href: apiVersionPath },
      { rel: [sourceCodeRelation], href: repositoryUrl, title: title('api.sourceCode') },
      { rel: [helpRelation], href: `${repositoryUrl}/wiki`, title: title('api.userGuide') },
      {
        rel: [licenseRelation],
        href: `${repositoryUrl}/blob/master/LICENSE`,
        title: title('api.licenceText'),
      },
    ],
  };
}

export function networkHref(networkId: string): string {
  return `${networksPath}/${networkId}`;
}

export function networkEntity(network: SirenNetwork) {
  return {
    rel: [networkRelation],
    class: ['device-network'],
    href: networkHref(network.networkId),
    properties: {
      networkId: network.networkId,
      code: network.code,
      name: network.name,
      theme: network.theme,
      isDefault: false,
    },
    ...(network.backgroundImageHref === undefined
      ? {}
      : { links: [{ rel: [backgroundImageRelation], href: network.backgroundImageHref }] }),
  };
}

export function deviceResource(networks: readonly SirenNetwork[]) {
  return {
    class: ['device'],
    properties: { name: 'Lab terminal' },
    entities: networks.map(networkEntity),
    links: [{ rel: [characterSessionRelation], href: sessionPath }],
  };
}

const endCharacterSessionAction = {
  name: 'end-character-session',
  href: sessionPath,
  method: 'DELETE',
  type: 'application/json',
  title: 'End the character session',
};

/** One network opened on this device, with the actions a player may take before signing in. */
export function networkResource(network: Pick<SirenNetwork, 'networkId' | 'name'>) {
  const href = networkHref(network.networkId);
  return {
    class: ['device-network'],
    properties: { name: network.name },
    links: [
      { rel: ['self'], href },
      { rel: [characterSessionRelation], href: sessionPath },
      { rel: [hackingSessionRelation], href: hackingSessionPath },
    ],
    actions: [
      proofAction('sign-in', `${href}/sign-in`, 'Sign in'),
      endCharacterSessionAction,
      proofAction('create-credentials', `${href}/credentials`, 'Create sign-in credentials'),
      proofAction('hacking-access', `${href}/hacking-access`, 'Hacking access'),
    ],
  };
}

/** An action that takes the proof of who a character is. */
function proofAction(name: string, href: string, title: string) {
  return {
    name,
    href,
    method: 'POST',
    type: 'application/json',
    title,
    fields: [
      { name: 'accessCode', type: 'password' },
      { name: 'userName', type: 'text' },
      { name: 'password', type: 'password' },
    ],
  };
}

/** A new device offers the register action; a registered device shows its name and networks. */
export function registrationResource(
  device: { readonly name: string } | null,
  networks: readonly SirenNetwork[],
) {
  return device === null
    ? {
        class: ['device-registration'],
        properties: {},
        entities: [],
        actions: [
          {
            name: 'register-device',
            href: registrationPath,
            method: 'POST',
            type: 'application/json',
            title: 'Register',
            fields: [
              { name: 'code', type: 'text' },
              { name: 'name', type: 'text' },
            ],
          },
        ],
      }
    : {
        class: ['device-registration'],
        properties: {
          device: {
            deviceId: 'device-1',
            name: device.name,
            networkIds: networks.map((network) => network.networkId),
            version: 1,
          },
        },
        entities: networks.map(networkEntity),
      };
}

/** Saved credentials; `signInRefusal` is the stable code saying why they did not sign the character in, if they did not. */
export function signInCredentialsResource(signInRefusal: string | null) {
  return { class: ['sign-in-credentials'], properties: { userName: 'kira', signInRefusal } };
}

export function characterSessionResource({ features = [], ...session }: SirenCharacterSession) {
  return {
    class: ['character-session'],
    properties: { sessionId: 's-1', ...session },
    links: [
      { rel: ['self'], href: sessionPath },
      { rel: [liveUpdatesRelation], href: livePath },
      { rel: [hackingChallengesRelation], href: '/api/v1/device/hacking-challenges' },
      { rel: [hackingSessionRelation], href: hackingSessionPath },
      ...features.map(({ relation, title, href = '/api/v1/sample' }) => ({
        rel: [relation],
        href,
        title,
      })),
    ],
    actions: [endCharacterSessionAction],
  };
}
