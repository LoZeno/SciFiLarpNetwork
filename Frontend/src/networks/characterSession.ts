import type { ApiClient } from '../api/client';
import type { SirenAction, SirenEntity, SirenLink } from '../api/siren';
import { networkSelectionPath } from './deviceNetworks';

export const signInActionName = 'sign-in';
export const createCredentialsActionName = 'create-credentials';
export const endCharacterSessionActionName = 'end-character-session';
export const characterSessionEndedCode = 'errors.characterSessionEnded';

/** The refusals shown under the CREDENTIALS: INVALID heading (SPEC-43, SPEC-68). */
const signInRefusalCodes: readonly string[] = [
  'errors.signInNotRecognised',
  'errors.signInPasswordNotRecognised',
  'errors.signInNotActive',
  'errors.signInNotRegisteredToday',
  'errors.signInNetworkNotAllowed',
  'errors.hackingNotAllowed',
];

/**
 * Ends the device's character session. The server succeeds when there is none, so sending it again is safe and the
 * client may give up on a slow answer.
 */
export async function endCharacterSession(client: ApiClient, action: SirenAction): Promise<void> {
  await client.submitAction(action, {}, { mayGiveUp: true });
}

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
  /** Tells this session from the next one on the same device. */
  readonly sessionId: string;
  readonly title: string | null;
  readonly name: string;
  /** Where the character receives messages in this network; `null` without an open inbox. */
  readonly inboxAddress: string | null;
  readonly networkCode: string;
  /** The session's links, with one for each feature the character may open now. */
  readonly links: readonly SirenLink[];
}

/** The address the session links by `relation`, or `null` when the character may not open it. */
export function characterLink(character: SignedInCharacter, relation: string): string | null {
  return character.links.find((link) => link.rel.includes(relation))?.href ?? null;
}

export function readSignedInCharacter(entity: SirenEntity): SignedInCharacter | null {
  const { sessionId, title, name, inboxAddress, networkCode } = entity.properties ?? {};
  if (
    typeof sessionId !== 'string' ||
    typeof name !== 'string' ||
    typeof networkCode !== 'string'
  ) {
    return null;
  }

  return {
    sessionId,
    title: typeof title === 'string' ? title : null,
    name,
    inboxAddress: typeof inboxAddress === 'string' ? inboxAddress : null,
    networkCode,
    links: entity.links ?? [],
  };
}

export function findAction(entity: SirenEntity, name: string): SirenAction | null {
  return entity.actions?.find((action) => action.name === name) ?? null;
}
