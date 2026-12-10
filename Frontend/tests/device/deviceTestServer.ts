import { vi } from 'vitest';
import { sirenMediaType } from '../../src/api/siren';

export interface TestNetwork {
  readonly networkId: string;
  readonly name: string;
  readonly theme: string;
  readonly isDefault?: boolean;
  readonly isSelected?: boolean;
}

export interface TestServerOptions {
  readonly registered?: boolean;
  readonly role?: string;
  readonly networks?: readonly TestNetwork[];
  readonly defaultNetworkName?: string | null;
  readonly device?: { readonly name: string; readonly version: number } | null;
  readonly submitError?: { readonly status: number; readonly code: string } | null;
  /** Holds the sign-in answer until this promise settles. */
  readonly signInHeld?: Promise<void>;
  readonly signInError?: { readonly status: number; readonly code: string } | null;
}

export interface RecordedRequest {
  readonly method: string;
  readonly path: string;
  readonly authorization: string | null;
  readonly body: unknown;
}

export const sampleNetworks: readonly TestNetwork[] = [
  { networkId: 'n-default', name: 'Public Net', theme: 'blue', isDefault: true, isSelected: true },
  { networkId: 'n-alpha', name: 'Alpha Group', theme: 'red' },
  { networkId: 'n-beta', name: 'Beta Group', theme: 'green' },
];

const token = 'test-token';

function siren(body: unknown, status = 200, headers: Record<string, string> = {}): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': sirenMediaType, ...headers },
  });
}

function error(status: number, code: string): Response {
  return siren({ class: ['error'], properties: { code } }, status);
}

function versionRoot(signedIn: boolean) {
  return {
    class: ['api', 'version'],
    properties: { version: 'v1' },
    links: [
      { rel: ['self'], href: '/api/v1' },
      { rel: ['urn:scifilarnetwork:rels:device'], href: '/api/v1/device' },
      ...(signedIn
        ? [
            {
              rel: ['urn:scifilarnetwork:rels:device-registration'],
              href: '/api/v1/device/registration',
            },
          ]
        : []),
    ],
    actions: signedIn
      ? []
      : [
          {
            name: 'administrator-sign-in',
            href: '/api/v1/admin/session',
            method: 'POST',
            type: 'application/json',
            title: 'Sign in',
          },
        ],
  };
}

function registration(options: TestServerOptions) {
  const device = options.device ?? null;
  return {
    class: ['device-registration'],
    properties: {
      ...(device === null
        ? {}
        : {
            device: { deviceId: 'd-1', name: device.name, networkIds: [], version: device.version },
          }),
      ...(options.defaultNetworkName === null
        ? {}
        : { defaultNetworkName: options.defaultNetworkName ?? 'Public Net' }),
    },
    entities: (options.networks ?? sampleNetworks).map((network) => ({
      rel: ['urn:scifilarnetwork:rels:network'],
      properties: {
        networkId: network.networkId,
        code: network.networkId,
        name: network.name,
        theme: network.theme,
        isDefault: network.isDefault === true,
        isSelected: network.isSelected === true,
      },
    })),
    actions: [
      device === null
        ? {
            name: 'register-device',
            href: '/api/v1/device/registration',
            method: 'POST',
            type: 'application/json',
            title: 'Register',
          }
        : {
            name: 'change-device-networks',
            href: '/api/v1/device/registration',
            method: 'PUT',
            type: 'application/json',
            title: 'Save',
          },
    ],
  };
}

/** Stubs `fetch` with a small in-memory backend and records every request it receives. */
export function stubDeviceServer(options: TestServerOptions = {}): RecordedRequest[] {
  const requests: RecordedRequest[] = [];
  vi.stubGlobal(
    'fetch',
    vi.fn<typeof fetch>(async (input, init) => {
      const url = new URL(input instanceof Request ? input.url : String(input));
      const method = (init?.method ?? 'GET').toUpperCase();
      const headers = new Headers(init?.headers);
      const authorization = headers.get('Authorization');
      const body = typeof init?.body === 'string' ? (JSON.parse(init.body) as unknown) : null;
      requests.push({ method, path: url.pathname, authorization, body });
      const signedIn = authorization === `Bearer ${token}`;

      switch (`${method} ${url.pathname}`) {
        case 'GET /api':
          return siren({
            class: ['api'],
            links: [{ rel: ['urn:scifilarnetwork:rels:latest-version'], href: '/api/v1' }],
          });
        case 'GET /api/v1':
          return siren(versionRoot(signedIn));
        case 'GET /api/v1/device':
          return options.registered === true
            ? siren({ class: ['device'], properties: { name: 'Lab terminal' } })
            : error(403, 'errors.deviceNotRegistered');
        case 'POST /api/v1/admin/session':
          await options.signInHeld;
          if (options.signInError) {
            return error(options.signInError.status, options.signInError.code);
          }
          return siren(
            {
              class: ['administrator-session'],
              properties: { role: options.role ?? 'administrator' },
              actions: [
                {
                  name: 'administrator-sign-out',
                  href: '/api/v1/admin/session',
                  method: 'DELETE',
                  type: 'application/json',
                  title: 'Sign out',
                },
              ],
            },
            200,
            { Authorization: `Bearer ${token}` },
          );
        case 'DELETE /api/v1/admin/session':
          return new Response(null, { status: 204 });
        case 'GET /api/v1/device/registration':
          return signedIn ? siren(registration(options)) : error(401, 'errors.unauthorized');
        case 'POST /api/v1/device/registration':
        case 'PUT /api/v1/device/registration':
          return options.submitError
            ? error(options.submitError.status, options.submitError.code)
            : siren(registration(options), method === 'POST' ? 201 : 200);
        default:
          return error(404, 'errors.notFound');
      }
    }),
  );
  return requests;
}
