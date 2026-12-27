/** Letters and digits that are not easily taken for another one. */
const hiddenKeys = [...'ABCDEFGHJKLMNPQRSTUVWXYZ23456789'];

function randomIndex(maximum: number): number {
  const range = 0x1_0000_0000;
  const limit = Math.floor(range / maximum) * maximum;
  let value: number;
  do {
    const randomValue = crypto.getRandomValues(new Uint32Array(1))[0];
    if (randomValue === undefined) {
      throw new Error('Unable to generate a local demonstration challenge.');
    }

    value = randomValue;
  } while (value >= limit);

  return value % maximum;
}

export interface HiddenKeys {
  readonly target: string;
  readonly penalties: readonly string[];
}

/** Draws a target and distinct penalty characters, as many as asked for or as the alphabet has left. */
export function drawHiddenKeys(penaltyCount: number): HiddenKeys {
  const target = drawKey([]);
  const penalties: string[] = [];
  while (penalties.length < Math.min(penaltyCount, hiddenKeys.length - 1)) {
    penalties.push(drawKey([target, ...penalties]));
  }

  return { target, penalties };
}

function drawKey(excluded: readonly string[]): string {
  const candidates = hiddenKeys.filter((character) => !excluded.includes(character));
  const chosen = candidates[randomIndex(candidates.length)];
  if (chosen === undefined) {
    throw new Error('Unable to generate a local demonstration challenge.');
  }

  return chosen;
}
