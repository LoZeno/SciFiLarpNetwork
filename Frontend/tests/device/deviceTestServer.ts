import { vi } from 'vitest';
import { sirenMediaType } from '../../src/api/siren';

export interface TestNetwork {
  readonly networkId: string;
  readonly name: string;
  readonly theme: string;
  readonly code?: string;
  readonly backgroundImageUrl?: string;
}

type TestError = { readonly status: number; readonly code: string } | null;

export interface TestServerOptions {
  readonly registered?: boolean;
  readonly networks?: readonly TestNetwork[];
  readonly device?: { readonly name: string } | null;
  readonly submitError?: { readonly status: number; readonly code: string } | null;
  /** Answers the registration read with this error instead. */
  readonly registrationError?: { readonly status: number; readonly code: string } | null;
  /** The device the registration read shows after a refused submit, as if another tab registered it meanwhile. */
  readonly deviceAfterSubmitError?: { readonly name: string } | null;
  /** The enabled networks the device resource lists; defaults to the sample networks. */
  readonly deviceNetworks?: readonly TestNetwork[];
  /** Answers the device resource with this error instead. */
  readonly deviceError?: TestError;
  /** Answers requests that open a network with this error instead. */
  readonly openNetworkError?: TestError;
  /** How many requests that open a network get `openNetworkError` before the rest succeed; all of them when absent. */
  readonly openNetworkFailures?: number;
}

export interface RecordedRequest {
  readonly method: string;
  readonly path: string;
  readonly authorization: string | null;
  readonly body: unknown;
}

export const sampleNetworks: readonly TestNetwork[] = [
  { networkId: 'n-default', name: 'Public Net', theme: 'blue' },
  { networkId: 'n-alpha', name: 'Alpha Group', theme: 'red' },
];

function siren(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': sirenMediaType },
  });
}

function error(status: number, code: string): Response {
  return siren({ class: ['error'], properties: { code } }, status);
}

const versionRoot = {
  class: ['api', 'version'],
  properties: { version: 'v1' },
  links: [
    { rel: ['self'], href: '/api/v1' },
    { rel: ['urn:scifilarnetwork:rels:device'], href: '/api/v1/device' },
    { rel: ['urn:scifilarnetwork:rels:device-registration'], href: '/api/v1/device/registration' },
  ],
};

function deviceResource(networks: readonly TestNetwork[]) {
  return {
    class: ['device'],
    properties: { name: 'Lab terminal' },
    entities: networks.map((network) => ({
      rel: ['urn:scifilarnetwork:rels:network'],
      class: ['device-network'],
      href: `/api/v1/device/networks/${network.networkId}`,
      properties: {
        networkId: network.networkId,
        code: network.code ?? network.networkId,
        name: network.name,
        theme: network.theme,
        isDefault: false,
      },
      ...(network.backgroundImageUrl === undefined
        ? {}
        : {
            links: [
              {
                rel: ['urn:scifilarnetwork:rels:background-image'],
                href: network.backgroundImageUrl,
              },
            ],
          }),
    })),
  };
}

const networkPathPattern = /^\/api\/v1\/device\/networks\/([^/]+)$/;

function openNetwork(
  method: string,
  path: string,
  options: TestServerOptions,
  takeFailure: () => boolean,
): Response {
  const networkId = networkPathPattern.exec(path)?.[1];
  if (method !== 'GET' || networkId === undefined) {
    return error(404, 'errors.notFound');
  }
  if (options.registered !== true) {
    return error(403, 'errors.deviceNotRegistered');
  }
  if (options.openNetworkError && takeFailure()) {
    return error(options.openNetworkError.status, options.openNetworkError.code);
  }
  const network = (options.deviceNetworks ?? sampleNetworks).find(
    (candidate) => candidate.networkId === networkId,
  );
  return network === undefined
    ? error(403, 'errors.deviceNetworkNotAllowed')
    : siren({ class: ['device-network'], properties: { name: network.name } });
}

function registration(device: { readonly name: string } | null, networks: readonly TestNetwork[]) {
  return {
    class: ['device-registration'],
    properties:
      device === null
        ? {}
        : { device: { deviceId: 'd-1', name: device.name, networkIds: [], version: 1 } },
    entities:
      device === null
        ? []
        : networks.map((network) => ({
            rel: ['urn:scifilarnetwork:rels:network'],
            properties: {
              networkId: network.networkId,
              code: network.networkId,
              name: network.name,
              theme: network.theme,
              isDefault: false,
            },
          })),
    ...(device === null
      ? {
          actions: [
            {
              name: 'register-device',
              href: '/api/v1/device/registration',
              method: 'POST',
              type: 'application/json',
              title: 'Register',
            },
          ],
        }
      : {}),
  };
}

/** Stubs `fetch` with a small in-memory backend and records every request it receives. */
export function stubDeviceServer(options: TestServerOptions = {}): RecordedRequest[] {
  const requests: RecordedRequest[] = [];
  let device = options.device ?? null;
  let openFailuresLeft = options.openNetworkFailures ?? Number.POSITIVE_INFINITY;
  const takeOpenFailure = () => {
    if (openFailuresLeft <= 0) {
      return false;
    }
    openFailuresLeft -= 1;
    return true;
  };
  vi.stubGlobal(
    'fetch',
    vi.fn<typeof fetch>(async (input, init) => {
      const url = new URL(input instanceof Request ? input.url : String(input));
      const method = (init?.method ?? 'GET').toUpperCase();
      const headers = new Headers(init?.headers);
      const body = typeof init?.body === 'string' ? (JSON.parse(init.body) as unknown) : null;
      requests.push({
        method,
        path: url.pathname,
        authorization: headers.get('Authorization'),
        body,
      });

      switch (`${method} ${url.pathname}`) {
        case 'GET /api':
          return siren({
            class: ['api'],
            links: [{ rel: ['urn:scifilarnetwork:rels:latest-version'], href: '/api/v1' }],
          });
        case 'GET /api/v1':
          return siren(versionRoot);
        case 'GET /api/v1/device':
          return options.registered === true
            ? options.deviceError
              ? error(options.deviceError.status, options.deviceError.code)
              : siren(deviceResource(options.deviceNetworks ?? sampleNetworks))
            : error(403, 'errors.deviceNotRegistered');
        case 'GET /api/v1/device/registration':
          return options.registrationError
            ? error(options.registrationError.status, options.registrationError.code)
            : siren(registration(device, options.networks ?? sampleNetworks));
        case 'POST /api/v1/device/registration':
          if (options.submitError) {
            device = options.deviceAfterSubmitError ?? device;
            return error(options.submitError.status, options.submitError.code);
          }
          return siren(
            registration({ name: 'Lab terminal' }, options.networks ?? sampleNetworks),
            201,
          );
        default:
          return openNetwork(method, url.pathname, options, takeOpenFailure);
      }
    }),
  );
  return requests;
}
