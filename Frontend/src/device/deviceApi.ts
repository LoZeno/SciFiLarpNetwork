import {
  ApiError,
  createApiBaseUrl,
  createApiClient,
  resolveApiTarget,
  type ApiClient,
} from '../api/client';
import { fetchAndReport } from '../api/connection';
import { deviceRelation, type SirenEntity } from '../api/siren';

export const deviceRegistrationPath = '/device-registration';
export const deviceNotRegisteredCode = 'errors.deviceNotRegistered';

const apiBasePath = import.meta.env.VITE_API_BASE_PATH || '/api';

export function createDeviceApiClient(
  getLanguage: () => string,
  getAccessToken: () => string | null = () => null,
): ApiClient {
  return createApiClient(
    createApiBaseUrl(apiBasePath, window.location.origin),
    fetchAndReport,
    getLanguage,
    getAccessToken,
  );
}

/** Shorter than the time between two questions, so that they never pile up. */
const answerTimeoutMs = 8_000;

/**
 * Asks the server for any answer, to learn whether it can be reached; the answer itself does not matter (SPEC-58).
 * A network that drops everything silently never ends a request, so no answer in time counts as no connection.
 */
export async function askServerForAnswer(): Promise<void> {
  try {
    await fetchAndReport(createApiBaseUrl(apiBasePath, window.location.origin), {
      cache: 'no-store',
      signal: AbortSignal.timeout(answerTimeoutMs),
    });
  } catch {
    return;
  }
}

/**
 * Resolves a server link the browser loads by itself, such as a picture, with the same guard as every API request.
 * @returns the address as a path on this origin, or `null` when the link leaves the configured API path.
 */
export function resolveApiAddress(href: string): string | null {
  const target = resolveApiTarget(href, createApiBaseUrl(apiBasePath, window.location.origin));
  return target === null ? null : `${target.pathname}${target.search}`;
}

export function linkHref(entity: SirenEntity, relation: string): string | null {
  return entity.links?.find((link) => link.rel.includes(relation))?.href ?? null;
}

/**
 * Asks the server whether this browser is a registered device.
 * @returns `false` only when the server says the device is not registered; `true` otherwise, so a server that
 * cannot be reached is reported by the page that needs it.
 */
export async function isDeviceRegistered(client: ApiClient): Promise<boolean> {
  try {
    const version = await client.discover();
    const deviceHref = linkHref(version, deviceRelation);
    if (deviceHref !== null) {
      await client.getResource(deviceHref);
    }

    return true;
  } catch (error: unknown) {
    return !(error instanceof ApiError && error.code === deviceNotRegisteredCode);
  }
}
