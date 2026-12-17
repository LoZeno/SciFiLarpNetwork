import type { SirenAction, SirenEntity } from '../api/siren';
import { networkSelectionPath } from './deviceNetworks';

export const signInActionName = 'sign-in';
export const createCredentialsActionName = 'create-credentials';
export const endCharacterSessionActionName = 'end-character-session';
export const characterSessionEndedCode = 'errors.characterSessionEnded';

/** The refusals shown under the CREDENTIALS: INVALID heading (SPEC-43). */
const signInRefusalCodes: readonly string[] = [
  'errors.signInNotRecognised',
  'errors.signInPasswordNotRecognised',
  'errors.signInNotActive',
  'errors.signInNotRegisteredToday',
  'errors.signInNetworkNotAllowed',
];

export function isSignInRefusal(code: string): boolean {
  return signInRefusalCodes.includes(code);
}

export function characterHomePath(code: string): string {
  return `${networkSelectionPath}/${encodeURIComponent(code)}/home`;
}

/** Why a signed-in character's page sent the player to the sign-in screen, which says so. */
export type SignInArrival = 'sessionEnded' | 'signedOut';

/** The navigation state a signed-in character's page opens the sign-in screen with. */
export interface SignInLocationState {
  readonly arrival: SignInArrival;
}

export function readSignInArrival(state: unknown): SignInArrival | null {
  if (typeof state !== 'object' || state === null || !('arrival' in state)) {
    return null;
  }

  return state.arrival === 'sessionEnded' || state.arrival === 'signedOut' ? state.arrival : null;
}

export interface SignedInCharacter {
  readonly title: string | null;
  readonly name: string;
  readonly networkCode: string;
}

export function readSignedInCharacter(entity: SirenEntity): SignedInCharacter | null {
  const { title, name, networkCode } = entity.properties ?? {};
  if (typeof name !== 'string' || typeof networkCode !== 'string') {
    return null;
  }

  return { title: typeof title === 'string' ? title : null, name, networkCode };
}

export function findAction(entity: SirenEntity, name: string): SirenAction | null {
  return entity.actions?.find((action) => action.name === name) ?? null;
}
