import { createContext, useContext } from 'react';
import type { SignedInCharacter } from '../networks/characterSession';

/** Set by the signed-in frame around the page it shows. */
export const SignedInCharacterContext = createContext<SignedInCharacter | null>(null);

/** The signed-in character, or `null` on an About page opened without one. */
export function useSignedInCharacterIfAny(): SignedInCharacter | null {
  return useContext(SignedInCharacterContext);
}

export function useSignedInCharacter(): SignedInCharacter {
  const character = useSignedInCharacterIfAny();
  if (character === null) {
    throw new Error('Pages of a signed-in character need the signed-in frame around them.');
  }
  return character;
}
