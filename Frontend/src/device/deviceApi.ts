import { ApiError, createApiBaseUrl, createApiClient, type ApiClient } from '../api/client';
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
    (input, init) => fetch(input, init),
    getLanguage,
    getAccessToken,
  );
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
