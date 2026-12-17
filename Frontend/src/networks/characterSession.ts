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

/** The navigation state that tells the sign-in screen the character's session has ended. */
export interface SignInLocationState {
  readonly sessionEnded: true;
}

export function isSessionEndedState(state: unknown): boolean {
  return typeof state === 'object' && state !== null && 'sessionEnded' in state;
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
