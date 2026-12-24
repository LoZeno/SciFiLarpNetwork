import { ApiError, type ActionValue } from './client';
import type { SirenAction, SirenEntity } from './siren';

/** A command that changes one record, before it gets its client request id. */
export interface RecordCommand {
  /** What it does, as the server's close action names it. */
  readonly kind: string;
  /** The record it changes, or the draft it was typed in when the record is new. */
  readonly subject: string;
  readonly action: SirenAction;
  readonly values: Readonly<Record<string, ActionValue>>;
}

/** An earlier command whose answer never arrived, and what it turned out to have done. */
export interface SettledCommand {
  readonly command: RecordCommand;
  readonly result: SirenEntity;
}

interface UnansweredCommand {
  readonly command: RecordCommand;
  readonly requestId: string;
}

export type SubmitAction = (
  action: SirenAction,
  values: Readonly<Record<string, ActionValue>>,
) => Promise<SirenEntity | null>;

/** Asks the server to close a request id; returns the request's first result, or `null` when it changed nothing. */
export type CloseRequest = (kind: string, requestId: string) => Promise<SirenEntity | null>;

/**
 * Gives commands their client request ids and keeps the one whose answer is missing, by the client request id rules of
 * the event-sourced domain document. It never sends anything by itself: an unanswered command goes out again only when
 * the player chooses the same action with nothing changed, and any other command first closes it.
 */
export class ClientRequests {
  private unanswered: UnansweredCommand | null = null;

  constructor(
    private readonly submit: SubmitAction,
    private readonly close: CloseRequest,
  ) {}

  /**
   * Call before `send`. Closes an earlier unanswered command unless `command` repeats it.
   * @param evenIfSame Closes a repeat too, for a command whose repeat must never go out unasked, such as a message.
   * @returns what the closed command had done, so `command` can be changed to fit; `null` when it had done nothing.
   */
  async settle(
    command: RecordCommand,
    { evenIfSame = false }: { readonly evenIfSame?: boolean } = {},
  ): Promise<SettledCommand | null> {
    const earlier = this.unanswered;
    if (earlier === null || (!evenIfSame && isSame(earlier.command, command))) {
      return null;
    }

    const result = await this.close(earlier.command.kind, earlier.requestId);
    this.unanswered = null;
    return result === null ? null : { command: earlier.command, result };
  }

  async send(command: RecordCommand): Promise<SirenEntity> {
    const requestId =
      this.unanswered !== null && isSame(this.unanswered.command, command)
        ? this.unanswered.requestId
        : newRequestId();
    this.unanswered = { command, requestId };
    try {
      const answer = await this.submit(command.action, { ...command.values, requestId });
      if (answer === null) {
        throw new ApiError(500, 'errors.requestFailed');
      }
      this.unanswered = null;
      return answer;
    } catch (error: unknown) {
      if (isRefusal(error)) {
        this.unanswered = null;
      }
      throw error;
    }
  }
}

/** Only a refusal says that nothing was saved; after any other failure the command may still have been carried out. */
export function isRefusal(error: unknown): boolean {
  return error instanceof ApiError && error.status >= 400 && error.status < 500;
}

function isSame(one: RecordCommand, other: RecordCommand): boolean {
  return (
    one.kind === other.kind &&
    one.subject === other.subject &&
    JSON.stringify(one.values) === JSON.stringify(other.values)
  );
}

/** A random version 4 UUID. `crypto.randomUUID` is missing on plain HTTP, which an event's local server may use. */
export function newRequestId(): string {
  const bytes = crypto.getRandomValues(new Uint8Array(16));
  bytes[6] = ((bytes[6] ?? 0) & 0x0f) | 0x40;
  bytes[8] = ((bytes[8] ?? 0) & 0x3f) | 0x80;
  const hex = Array.from(bytes, (byte) => byte.toString(16).padStart(2, '0')).join('');
  return [
    hex.slice(0, 8),
    hex.slice(8, 12),
    hex.slice(12, 16),
    hex.slice(16, 20),
    hex.slice(20),
  ].join('-');
}
