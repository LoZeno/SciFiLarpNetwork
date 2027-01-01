import { ApiError, type ApiClient } from '../api/client';
import { backgroundImageRelation, deviceRelation, type SirenEntity } from '../api/siren';
import { linkHref, resolveApiAddress } from '../device/deviceApi';

/** One of this device's enabled networks, as the server lists it (SPEC-41). */
export interface DeviceNetwork {
  readonly networkId: string;
  readonly code: string;
  readonly name: string;
  readonly theme: string;
  /** Opening this address runs the server's device check for the network. */
  readonly href: string;
  /** The network's uploaded background image; absent when the theme's image is used. */
  readonly backgroundImageUrl?: string;
}

/** How a network looks on screen, also one that this device may not open itself (SPEC-50). */
export type NetworkLook = Omit<DeviceNetwork, 'href'>;

export const networkSelectionPath = '/networks';
/** The device check refuses the network: it was disabled or taken off this device. */
export const networkNotAllowedCode = 'errors.deviceNetworkNotAllowed';

export function networkSignInPath(code: string): string {
  return `${networkSelectionPath}/${encodeURIComponent(code)}/sign-in`;
}

export function createCredentialsPath(code: string): string {
  return `${networkSelectionPath}/${encodeURIComponent(code)}/create-credentials`;
}

/** The network that a character signed in to `code` breached through a bridge (SPEC-50). */
export function remoteHackingPath(code: string): string {
  return `${networkSelectionPath}/${encodeURIComponent(code)}/remote-hacking`;
}

export function hackingAccessPath(code: string): string {
  return `${networkSelectionPath}/${encodeURIComponent(code)}/hacking-access`;
}

function stringProperty(entity: SirenEntity, name: string): string | null {
  const value = entity.properties?.[name];
  return typeof value === 'string' ? value : null;
}

export function readNetworkLook(entity: SirenEntity): NetworkLook | null {
  const networkId = stringProperty(entity, 'networkId');
  const code = stringProperty(entity, 'code');
  const name = stringProperty(entity, 'name');
  const theme = stringProperty(entity, 'theme');
  if (networkId === null || code === null || name === null || theme === null) {
    return null;
  }

  const backgroundImageHref = linkHref(entity, backgroundImageRelation);
  const backgroundImageUrl =
    backgroundImageHref === null ? null : resolveApiAddress(backgroundImageHref);
  return {
    networkId,
    code,
    name,
    theme,
    ...(backgroundImageUrl === null ? {} : { backgroundImageUrl }),
  };
}

function readNetwork(entity: SirenEntity): DeviceNetwork | null {
  const look = readNetworkLook(entity);
  return look === null || !entity.href ? null : { ...look, href: entity.href };
}

/**
 * Loads this device's enabled networks, default first and then by name, as the server orders them.
 * @throws ApiError with `errors.deviceNotRegistered` when the browser is not a registered device.
 */
export async function loadDeviceNetworks(client: ApiClient): Promise<readonly DeviceNetwork[]> {
  const deviceHref = linkHref(await client.discover(), deviceRelation);
  if (deviceHref === null) {
    throw new ApiError(500, 'errors.requestFailed');
  }

  const device = await client.getResource(deviceHref);
  return (device.entities ?? []).map(readNetwork).filter((network) => network !== null);
}
