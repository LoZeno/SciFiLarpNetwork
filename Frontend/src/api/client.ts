import {
  latestVersionRelation,
  parseSirenEntity,
  sirenMediaType,
  type SirenAction,
  type SirenEntity,
} from './siren';

/** What a refusal names, by detail key, such as the contacts or files it is about. */
export type ErrorDetails = Readonly<Record<string, readonly string[]>>;

export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly code: string,
    readonly details: ErrorDetails = {},
    /** How long the server asks to wait before another try; `null` when it does not say. */
    readonly retryAfterSeconds: number | null = null,
  ) {
    super(code);
    this.name = 'ApiError';
  }
}

export function createApiBaseUrl(apiBasePath: string, origin: string): URL {
  const base = new URL(apiBasePath, origin);
  if (
    !['http:', 'https:'].includes(base.protocol) ||
    base.origin !== new URL(origin).origin ||
    base.pathname === '/' ||
    base.search !== '' ||
    base.hash !== ''
  ) {
    throw new Error('The API base must be an HTTP(S) path on the current origin.');
  }

  base.pathname = withoutTrailingSlashes(base.pathname) || '/';
  return base;
}

function withoutTrailingSlashes(path: string): string {
  let end = path.length;
  while (end > 0 && path[end - 1] === '/') {
    end--;
  }
  return path.slice(0, end);
}

export function resolveApiTarget(href: string, apiBaseUrl: URL): URL | null {
  try {
    const resolutionBase = apiBaseUrl.pathname.endsWith('/')
      ? apiBaseUrl
      : new URL(`${apiBaseUrl.pathname}/`, apiBaseUrl.origin);
    const target = new URL(href, resolutionBase);
    const basePath = withoutTrailingSlashes(apiBaseUrl.pathname);
    const isWithinApiPath =
      basePath === '' ||
      basePath === '/' ||
      target.pathname === basePath ||
      target.pathname.startsWith(`${basePath}/`);

    if (
      target.origin !== apiBaseUrl.origin ||
      target.protocol !== apiBaseUrl.protocol ||
      target.username !== '' ||
      target.password !== '' ||
      target.hash !== '' ||
      !isWithinApiPath
    ) {
      return null;
    }

    return target;
  } catch {
    return null;
  }
}

function errorCode(value: unknown): string {
  if (typeof value !== 'object' || value === null || !('properties' in value)) {
    return 'errors.requestFailed';
  }

  const properties = value.properties;
  if (
    typeof properties === 'object' &&
    properties !== null &&
    'code' in properties &&
    typeof properties.code === 'string'
  ) {
    return properties.code;
  }

  return 'errors.requestFailed';
}

function errorDetails(value: unknown): ErrorDetails {
  if (typeof value !== 'object' || value === null || !('properties' in value)) {
    return {};
  }
  const { properties } = value;
  if (typeof properties !== 'object' || properties === null || !('errors' in properties)) {
    return {};
  }
  const { errors } = properties;
  if (typeof errors !== 'object' || errors === null) {
    return {};
  }
  return Object.fromEntries(
    Object.entries(errors).flatMap(([key, list]: [string, unknown]) =>
      Array.isArray(list) && list.every((item) => typeof item === 'string')
        ? [[key, list as readonly string[]]]
        : [],
    ),
  );
}

/** The server sends whole seconds, never a date. */
function retryAfterSeconds(headers: Headers): number | null {
  const wait = headers.get('Retry-After');
  return wait !== null && /^\d+$/.test(wait) ? Number(wait) : null;
}

export type ActionValue =
  | string
  | number
  | boolean
  | readonly string[]
  | readonly Readonly<Record<string, string | number>>[];

/** A signed-in administrator session. The token stays in memory only. */
export interface ApiSession {
  readonly entity: SirenEntity;
  readonly token: string;
}

export interface ActionOptions {
  /**
   * Whether the request may be given up on when the server is slow: true for an action that changes nothing, or whose
   * effect can be learned afterwards, such as a command with a client request id. Any other action waits for its
   * answer, because it may still be carried out after the client gives up.
   */
  readonly mayGiveUp?: boolean;
}

/** Sends one request; `mayGiveUp` is true for every read, and for the actions whose caller says so. */
export type ApiRequest = (input: URL, init: RequestInit, mayGiveUp: boolean) => Promise<Response>;

export interface ApiClient {
  getResource(href: string): Promise<SirenEntity>;
  discover(): Promise<SirenEntity>;
  submitAction(
    action: SirenAction,
    values: Readonly<Record<string, ActionValue>>,
    options?: ActionOptions,
  ): Promise<SirenEntity | null>;
  /** Submits a sign-in action and returns the bearer token the server sent in its `Authorization` header. */
  signIn(action: SirenAction, values: Readonly<Record<string, ActionValue>>): Promise<ApiSession>;
}

function bearerToken(header: string | null): string | null {
  const match = header === null ? null : /^Bearer\s+(\S+)$/i.exec(header.trim());
  return match?.[1] ?? null;
}

/**
 * @param getAccessToken Returns the administrator bearer token to send, or `null` to send none.
 */
export function createApiClient(
  apiBaseUrl: URL,
  request: ApiRequest = (input, init) => fetch(input, init),
  getLanguage: () => string = () => 'en',
  getAccessToken: () => string | null = () => null,
): ApiClient {
  async function send(
    href: string,
    init: RequestInit,
    mayGiveUp: boolean,
  ): Promise<{ entity: SirenEntity | null; status: number; headers: Headers }> {
    const target = resolveApiTarget(href, apiBaseUrl);
    if (target === null) {
      throw new ApiError(400, 'errors.requestFailed');
    }

    const token = getAccessToken();
    const response = await request(
      target,
      {
        ...init,
        headers: {
          Accept: sirenMediaType,
          'Accept-Language': getLanguage(),
          ...(token === null ? {} : { Authorization: `Bearer ${token}` }),
          ...init.headers,
        },
      },
      mayGiveUp,
    );

    if (!response.ok) {
      let payload: unknown;
      try {
        payload = await response.json();
      } catch {
        payload = null;
      }

      throw new ApiError(
        response.status,
        errorCode(payload),
        errorDetails(payload),
        retryAfterSeconds(response.headers),
      );
    }

    if (response.status === 204 || response.headers.get('content-length') === '0') {
      return { entity: null, status: response.status, headers: response.headers };
    }

    const contentType = response.headers.get('content-type')?.split(';', 1)[0]?.trim();
    if (contentType !== sirenMediaType) {
      throw new ApiError(response.status, 'errors.requestFailed');
    }

    const entity = parseSirenEntity(await response.json());
    if (entity === null) {
      throw new ApiError(response.status, 'errors.requestFailed');
    }

    return { entity, status: response.status, headers: response.headers };
  }

  async function getResource(href: string): Promise<SirenEntity> {
    const result = await send(href, { method: 'GET' }, true);
    if (result.entity === null) {
      throw new ApiError(result.status, 'errors.requestFailed');
    }

    return result.entity;
  }

  return {
    getResource,
    async discover() {
      const root = await getResource(apiBaseUrl.href);
      const versionLink = root.links?.find((link) => link.rel.includes(latestVersionRelation));
      return versionLink === undefined ? root : getResource(versionLink.href);
    },
    async submitAction(action, values, options = {}) {
      return (await sendAction(action, values, options.mayGiveUp ?? false)).entity;
    },
    async signIn(action, values) {
      const result = await sendAction(action, values, false);
      const token = bearerToken(result.headers.get('Authorization'));
      if (result.entity === null || token === null) {
        throw new ApiError(result.status, 'errors.requestFailed');
      }

      return { entity: result.entity, token };
    },
  };

  function sendAction(
    action: SirenAction,
    values: Readonly<Record<string, ActionValue>>,
    mayGiveUp: boolean,
  ) {
    const method = action.method.toUpperCase();
    if (
      !['POST', 'PUT', 'PATCH', 'DELETE'].includes(method) ||
      action.type !== 'application/json'
    ) {
      throw new ApiError(400, 'errors.requestFailed');
    }

    return send(
      action.href,
      {
        method,
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(values),
      },
      mayGiveUp,
    );
  }
}
