import { newRequestId } from '../api/clientRequests';
import { encryptionKeys, type EncryptionGame } from './encryptionGame';

const progressKey = 'scifi-larp-network.encryption-progress';

/** How many games are kept, so that ones never finished do not pile up. */
const gamesKept = 20;

/** How far a minigame got. */
export interface EncryptionProgressState {
  /** How many keys counted. */
  readonly pressed: number;
  /** How long it was played, without the time away. */
  readonly playedMs: number;
  /** What the finished game is sent with, the same after a reload so that it is saved once. */
  readonly requestId: string;
}

interface SavedGame extends EncryptionProgressState {
  readonly gameId: string;
  readonly level: number;
  readonly keys: number;
}

/**
 * Where a game was left on this device (SPEC-73), or its start. Only the character who plays it gets its id from the
 * server, so nobody else finds it.
 */
export function readProgress(game: EncryptionGame): EncryptionProgressState {
  const saved = readGames().find((other) => isOf(other, game));
  return saved?.keys === encryptionKeys(game)
    ? saved
    : { pressed: 0, playedMs: 0, requestId: newRequestId() };
}

/** The level a game was last played at; `null` when it has not begun on this device. */
export function levelBegun(gameId: string | null): number | null {
  return readGames().find((saved) => saved.gameId === gameId)?.level ?? null;
}

/**
 * How much of a game was played on this device, by the keys that counted at the fastest pace. A game played at more than one
 * level counts by the one that got furthest.
 */
export function playedSeconds(gameId: string | null, maxKeystrokesPerSecond: number): number {
  const pressed = readGames()
    .filter((saved) => saved.gameId === gameId)
    .map((saved) => saved.pressed);
  return Math.floor(Math.max(0, ...pressed) / maxKeystrokesPerSecond);
}

export function saveProgress(game: EncryptionGame, progress: EncryptionProgressState): void {
  const saved: SavedGame = {
    ...progress,
    gameId: game.gameId,
    level: game.choice.level,
    keys: encryptionKeys(game),
  };
  writeGames([saved, ...readGames().filter((other) => !isOf(other, game))].slice(0, gamesKept));
}

export function forgetProgress({ gameId }: EncryptionGame): void {
  writeGames(readGames().filter((saved) => saved.gameId !== gameId));
}

function isOf(saved: SavedGame, { gameId, choice }: EncryptionGame): boolean {
  return saved.gameId === gameId && saved.level === choice.level;
}

function readGames(): readonly SavedGame[] {
  try {
    const saved: unknown = JSON.parse(window.localStorage.getItem(progressKey) ?? '[]');
    return Array.isArray(saved) ? saved.filter(isSavedGame) : [];
  } catch {
    // Browser storage is optional; without it a game starts over.
    return [];
  }
}

function writeGames(games: readonly SavedGame[]): void {
  try {
    window.localStorage.setItem(progressKey, JSON.stringify(games));
  } catch {
    // The game still goes on for as long as it stays open.
  }
}

function isSavedGame(value: unknown): value is SavedGame {
  const { gameId, level, keys, pressed, playedMs, requestId } = (value ?? {}) as Readonly<
    Record<string, unknown>
  >;
  return (
    typeof gameId === 'string' &&
    typeof requestId === 'string' &&
    [level, keys, pressed, playedMs].every((number) => typeof number === 'number' && number >= 0)
  );
}
