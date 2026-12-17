import {
  backgroundImageRelation,
  characterSessionRelation,
  deviceRegistrationRelation,
  deviceRelation,
  latestVersionRelation,
  sirenMediaType,
} from '../../src/api/siren';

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
}

export function sirenResponse(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': sirenMediaType },
  });
}

/** A refusal: the HTTP status and the stable error code in a Siren error entity. */
export function errorResponse(status: number, code: string): Response {
  return sirenResponse({ class: ['error'], properties: { code } }, status);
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
  ],
};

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
    ],
    actions: [
      {
        name: 'sign-in',
        href: `${href}/sign-in`,
        method: 'POST',
        type: 'application/json',
        title: 'Sign in',
        fields: [
          { name: 'accessCode', type: 'password' },
          { name: 'userName', type: 'text' },
          { name: 'password', type: 'password' },
        ],
      },
      endCharacterSessionAction,
      {
        name: 'create-credentials',
        href: `${href}/credentials`,
        method: 'POST',
        type: 'application/json',
        title: 'Create sign-in credentials',
        fields: [
          { name: 'accessCode', type: 'password' },
          { name: 'userName', type: 'text' },
          { name: 'password', type: 'password' },
        ],
      },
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
      ...features.map(({ relation, title }) => ({
        rel: [relation],
        href: '/api/v1/sample',
        title,
      })),
    ],
    actions: [endCharacterSessionAction],
  };
}
