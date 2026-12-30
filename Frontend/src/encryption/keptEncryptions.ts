import type { ApiClient } from '../api/client';
import type { SirenAction } from '../api/siren';
import { useSessionState } from '../signedIn/sessionMemory';
import { useSignedInCharacter } from '../signedIn/signedInCharacter';
import { cancelEncryptionRequest, type EncryptionRequest } from './encryptionRequest';

const keptKey = 'scifi-larp-network.kept-encryptions';

/** The encrypted folder that something is to be moved into. */
export interface MoveDestination {
  readonly folderId: string;
}

/** A request that a helper has opened, which waits for its owner while its pop-over is closed (SPEC-73). */
export interface KeptEncryption {
  /** What it is for, such as one file. */
  readonly subject: string;
  readonly href: string;
  readonly cancel: SirenAction;
  /** `null` when it only encrypts something where it is. */
  readonly destination: MoveDestination | null;
}

interface SessionEncryptions {
  readonly sessionId: string;
  readonly kept: readonly KeptEncryption[];
}

/** The request kept for one item, if any. It also survives a reload of the page, for the same character's session. */
export function useKeptEncryption(client: ApiClient, subject: string) {
  const { sessionId } = useSignedInCharacter();
  const [all, setAll] = useSessionState<readonly KeptEncryption[]>('encryption.kept', () =>
    readKept(sessionId),
  );
  const kept = all.find((other) => other.subject === subject) ?? null;

  function change(update: (current: readonly KeptEncryption[]) => readonly KeptEncryption[]) {
    setAll(update);
    // Another tab of the same session may have kept requests that this one never read.
    writeKept({ sessionId, kept: update(readKept(sessionId)) });
  }

  function drop() {
    change((current) => current.filter((other) => other.subject !== subject));
  }

  return {
    kept,
    keep({ href, cancel }: EncryptionRequest, destination: MoveDestination | null) {
      change((current) => [
        ...current.filter((other) => other.subject !== subject),
        { subject, href, cancel, destination },
      ]);
    },
    /** The request is over, or was used. */
    drop,
    giveUp() {
      if (kept !== null) {
        cancelEncryptionRequest(client, kept);
        drop();
      }
    },
  };
}

function readKept(sessionId: string): readonly KeptEncryption[] {
  try {
    const saved = JSON.parse(
      window.localStorage.getItem(keptKey) ?? 'null',
    ) as SessionEncryptions | null;
    return saved?.sessionId === sessionId && Array.isArray(saved.kept)
      ? saved.kept.filter(isKept)
      : [];
  } catch {
    // Browser storage is optional; without it a reload loses the way back to the request.
    return [];
  }
}

function writeKept(encryptions: SessionEncryptions): void {
  try {
    window.localStorage.setItem(keptKey, JSON.stringify(encryptions));
  } catch {
    // The request is still kept until the page is reloaded.
  }
}

function isKept(value: Partial<KeptEncryption> | null): value is KeptEncryption {
  return (
    typeof value?.subject === 'string' &&
    typeof value.href === 'string' &&
    typeof value.cancel?.href === 'string' &&
    typeof value.cancel.method === 'string' &&
    (value.destination === null || typeof value.destination?.folderId === 'string')
  );
}
