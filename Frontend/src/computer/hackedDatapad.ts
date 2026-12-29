import type { ApiClient } from '../api/client';
import { openedDatapadRelation, type SirenAction, type SirenEntity } from '../api/siren';
import { readDatapadTree } from '../datapads/datapads';
import { linkHref } from '../device/deviceApi';
import type { HackedTarget } from '../hacking/HackingChallengeLayer';
import type { ChallengeTarget } from '../hacking/hackingChallenge';
import { unreadable } from '../identification/cardIdentification';
import type { ComputerDatapad } from './useComputerDatapad';

/** A datapad on the Computer screen (SPEC-37): its names and locks, never the text of a file. */
export interface HackedDatapad extends ComputerDatapad {
  /** The same opening on the Datapads screen, where its open files are read. */
  readonly readerHref: string;
  readonly datapadId: string;
  /** The level that protects it, only when a hacker may know it. */
  readonly level: number | null;
}

/** @param code The access code, or the QR code of a card; the server tells them apart. */
export async function openDatapadToHack(
  client: ApiClient,
  action: SirenAction,
  code: string,
): Promise<HackedDatapad> {
  return readHacked(await client.submitAction(action, { accessCode: code }, { mayGiveUp: true }));
}

export async function loadDatapadToHack(client: ApiClient, href: string): Promise<HackedDatapad> {
  return readHacked(await client.getResource(href));
}

function readHacked(entity: SirenEntity | null): HackedDatapad {
  if (entity === null) {
    throw unreadable();
  }
  const { datapadId, level } = entity.properties ?? {};
  const href = linkHref(entity, 'self');
  const readerHref = linkHref(entity, openedDatapadRelation);
  if (typeof datapadId !== 'string' || href === null || readerHref === null) {
    throw unreadable();
  }
  return {
    ...readDatapadTree(entity),
    href,
    readerHref,
    datapadId,
    level: typeof level === 'number' ? level : null,
  };
}

const targetKinds = ['datapad', 'datapadFolder', 'datapadFile'] as const;

export type DatapadTargetKind = (typeof targetKinds)[number];

export function datapadTargetKind({ kind }: ChallengeTarget): DatapadTargetKind | null {
  return targetKinds.find((known) => known === kind) ?? null;
}

/** What a challenge is played against, when it is `datapad` or something shown in it. */
export function targetIn(datapad: HackedDatapad, target: ChallengeTarget): HackedTarget | null {
  const { id } = target;
  switch (datapadTargetKind(target)) {
    case 'datapad':
      return id === datapad.datapadId ? hacked(target, datapad.name, datapad.level) : null;
    case 'datapadFolder': {
      const folder = datapad.folders.find(({ folderId }) => folderId === id);
      return folder === undefined ? null : hacked(target, folder.name, folder.encryptionLevel);
    }
    case 'datapadFile': {
      const file = datapad.files.find(({ fileId }) => fileId === id);
      return file === undefined ? null : hacked(target, file.title, file.encryptionLevel);
    }
    case null:
      return null;
  }
}

function hacked(
  { kind, id }: ChallengeTarget,
  name: string,
  level: number | null | undefined,
): HackedTarget {
  return { kind, id, name, level: level ?? null, takesPlug: true };
}
