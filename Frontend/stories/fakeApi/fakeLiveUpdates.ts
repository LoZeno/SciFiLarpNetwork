import type { LiveHandlers, LiveUpdates } from '../../src/liveUpdates/liveUpdates';

/**
 * The player live-update hub, in memory, for stories and tests: the browser has no server to connect to, and SignalR
 * would report every failed attempt as an error. Each connection opens on the next turn of the event loop.
 */
export class FakeLiveUpdates implements LiveUpdates {
  private reachable = true;
  private held: (() => void)[] | null = null;
  private readonly open = new Set<LiveHandlers>();

  /** @param retryDelayMs Short, so a test does not wait for a closed connection to be opened again. */
  constructor(readonly retryDelayMs = 10) {}

  readonly connect = (_address: string, handlers: LiveHandlers) => {
    let stopped = false;
    const start = () => {
      if (stopped) {
        return;
      }
      if (this.reachable) {
        this.open.add(handlers);
        this.sendFirstSignals(handlers);
      } else {
        handlers.onClosed();
      }
    };
    setTimeout(() => {
      if (this.held === null) {
        start();
      } else {
        this.held.push(start);
      }
    }, 0);
    return {
      stop: () => {
        stopped = true;
        this.open.delete(handlers);
      },
    };
  };

  /** New connections wait to open until `releaseStarts`, as a slow first connection does. */
  holdStarts(): void {
    this.held ??= [];
  }

  releaseStarts(): void {
    const held = this.held ?? [];
    this.held = null;
    held.forEach((start) => start());
  }

  /** How many connections are open now. */
  get connections(): number {
    return this.open.size;
  }

  /** The bare signal the server sends when something changed in the character's inbox. */
  signalInboxChanged(): void {
    [...this.open].forEach((handlers) => handlers.onInboxChanged());
  }

  /** The bare signal the server sends when the news of the signed-in network changed, or the character read some. */
  signalFeedChanged(): void {
    [...this.open].forEach((handlers) => handlers.onFeedChanged());
  }

  /** The bare signal the server sends when the level of the character's Storage changed. */
  signalStorageChanged(): void {
    [...this.open].forEach((handlers) => handlers.onStorageChanged());
  }

  /** The bare signal the server sends when the character's breach alerts changed. */
  signalAlertsChanged(): void {
    [...this.open].forEach((handlers) => handlers.onAlertsChanged());
  }

  /** The server closes every connection, as it does when the character session ends. */
  close(): void {
    const closed = [...this.open];
    this.open.clear();
    closed.forEach((handlers) => handlers.onClosed());
  }

  /** The network drops: open connections close, and every new one fails until `comeBack`. */
  goDown(): void {
    this.reachable = false;
    this.close();
  }

  comeBack(): void {
    this.reachable = true;
  }

  /** The connection drops and comes back by itself, as SignalR's automatic reconnect does. */
  reconnect(): void {
    [...this.open].forEach((handlers) => this.sendFirstSignals(handlers));
  }

  /** The server sends one signal of each kind to a connection it has just registered, a moment after it opens. */
  private sendFirstSignals(handlers: LiveHandlers): void {
    setTimeout(() => {
      if (this.open.has(handlers)) {
        handlers.onFeedChanged();
        handlers.onStorageChanged();
        handlers.onAlertsChanged();
        handlers.onInboxChanged();
      }
    }, 0);
  }
}
