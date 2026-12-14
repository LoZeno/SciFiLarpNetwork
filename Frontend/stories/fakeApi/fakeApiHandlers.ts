import { http, HttpResponse, type HttpHandler } from 'msw/http';
import { delay } from 'msw/utils/delay';
import { sirenMediaType } from '../../src/api/siren';
import {
  isFailure,
  pending,
  type FakeAnswer,
  type FakeApiScenario,
  type FakeFailure,
  type FakeNetwork,
} from './FakeApiScenario';

const relation = (name: string) => `urn:scifilarnetwork:rels:${name}`;
const networksPath = '/api/v1/device/networks';
const sessionPath = '/api/v1/device/character-session';

function siren(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': sirenMediaType },
  });
}

function refusal({ status, code }: FakeFailure): Response {
  return siren({ class: ['error'], properties: { code } }, status);
}

/** Answers `answer`: never for `pending`, with the refusal for a failure, otherwise with `succeed(answer)`. */
async function respond<TSuccess>(
  answer: FakeAnswer<TSuccess>,
  succeed: (success: TSuccess) => Response,
): Promise<Response> {
  if (answer === pending) {
    await delay('infinite');
  }
  return isFailure(answer) ? refusal(answer) : succeed(answer as TSuccess);
}

/** A small coloured picture standing in for a network's uploaded background image. */
const backgroundImage = `<svg xmlns="http://www.w3.org/2000/svg" width="1600" height="900" viewBox="0 0 1600 900">
<defs><linearGradient id="sky" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#1b0f3a"/><stop offset="1" stop-color="#d9772b"/></linearGradient></defs>
<rect width="1600" height="900" fill="url(#sky)"/><circle cx="1180" cy="560" r="210" fill="#f6c453" opacity="0.8"/></svg>`;

function networkEntity(network: FakeNetwork, theme: string) {
  const href = `${networksPath}/${network.code}`;
  return {
    rel: [relation('network')],
    class: ['device-network'],
    href,
    properties: {
      networkId: `network-${network.code}`,
      code: network.code,
      name: network.name,
      theme: network.theme ?? theme,
      isDefault: false,
    },
    ...(network.backgroundImage === true
      ? { links: [{ rel: [relation('background-image')], href: `${href}/background-image` }] }
      : {}),
  };
}

function networkResource(network: FakeNetwork) {
  const href = `${networksPath}/${network.code}`;
  return {
    class: ['device-network'],
    properties: { name: network.name },
    links: [
      { rel: ['self'], href },
      { rel: [relation('character-session')], href: sessionPath },
    ],
    actions: [
      {
        name: 'sign-in',
        href: `${href}/sign-in`,
        method: 'POST',
        type: 'application/json',
        title: 'Sign in',
        fields: [{ name: 'accessCode', type: 'text' }],
      },
      {
        name: 'end-character-session',
        href: sessionPath,
        method: 'DELETE',
        type: 'application/json',
        title: 'End the character session',
      },
    ],
  };
}

const registerAction = {
  name: 'register-device',
  href: '/api/v1/device/registration',
  method: 'POST',
  type: 'application/json',
  title: 'Register',
  fields: [
    { name: 'code', type: 'text' },
    { name: 'name', type: 'text' },
  ],
};

function registrationResource(
  deviceName: string | null,
  networks: readonly FakeNetwork[],
  theme: string,
) {
  return deviceName === null
    ? { class: ['device-registration'], properties: {}, actions: [registerAction] }
    : {
        class: ['device-registration'],
        properties: { device: { deviceId: 'device-1', name: deviceName, version: 1 } },
        entities: networks.map((network) => networkEntity(network, theme)),
      };
}

/** The networks most stories use: none keeps a theme, so they all follow the toolbar. */
export const sampleNetworks: readonly FakeNetwork[] = [
  { code: 'public', name: 'Public Net' },
  { code: 'alpha', name: 'Alpha Group' },
  { code: 'medbay', name: 'Medical Bay' },
];

/**
 * Builds the Siren API of `scenario`.
 * @param theme Returns the theme chosen in the toolbar when a request arrives, so switching it needs no new handlers.
 */
export function fakeApiHandlers(scenario: FakeApiScenario, theme: () => string): HttpHandler[] {
  const device = scenario.device ?? sampleNetworks;
  const deviceNetworks = Array.isArray(device) ? (device as readonly FakeNetwork[]) : [];
  const findNetwork = (code: unknown) =>
    deviceNetworks.find((network) => network.code === code) ?? null;
  let registration = scenario.registration ?? 'new';

  return [
    http.get('*/api', () =>
      siren({
        class: ['api'],
        links: [{ rel: [relation('latest-version')], href: '/api/v1' }],
      }),
    ),
    http.get('*/api/v1', () =>
      siren({
        class: ['api', 'version'],
        properties: { version: 'v1' },
        links: [
          { rel: ['self'], href: '/api/v1' },
          { rel: [relation('device')], href: '/api/v1/device' },
          { rel: [relation('device-registration')], href: '/api/v1/device/registration' },
        ],
      }),
    ),
    http.get('*/api/v1/device', () =>
      respond(device, (networks) =>
        networks === 'notRegistered'
          ? refusal({ status: 403, code: 'errors.deviceNotRegistered' })
          : siren({
              class: ['device'],
              properties: { name: 'Lab terminal' },
              entities: networks.map((network) => networkEntity(network, theme())),
            }),
      ),
    ),
    http.get('*/api/v1/device/registration', () =>
      respond(registration, (answer) =>
        siren(
          registrationResource(
            answer === 'new' ? null : answer.deviceName,
            deviceNetworks,
            theme(),
          ),
        ),
      ),
    ),
    http.post('*/api/v1/device/registration', async () => {
      const answer = scenario.register ?? 'registered';
      if (isFailure(answer) && scenario.registeredMeanwhile !== undefined) {
        registration = { deviceName: scenario.registeredMeanwhile };
      }
      return respond(answer, () =>
        siren(registrationResource('Lab terminal', deviceNetworks, theme()), 201),
      );
    }),
    http.get('*/api/v1/device/networks/:code/background-image', () =>
      HttpResponse.text(backgroundImage, { headers: { 'Content-Type': 'image/svg+xml' } }),
    ),
    http.get('*/api/v1/device/networks/:code', ({ params }) => {
      const network = findNetwork(params.code);
      return network === null
        ? refusal({ status: 403, code: 'errors.deviceNetworkNotAllowed' })
        : respond(scenario.openNetwork ?? 'open', () => siren(networkResource(network)));
    }),
    http.post('*/api/v1/device/networks/:code/sign-in', ({ params }) =>
      respond(scenario.signIn ?? 'signedIn', () =>
        siren(
          {
            class: ['character-session'],
            properties: { title: null, name: 'Kira', networkCode: params.code },
          },
          201,
        ),
      ),
    ),
    http.delete(`*${sessionPath}`, () => new HttpResponse(null, { status: 204 })),
  ];
}
