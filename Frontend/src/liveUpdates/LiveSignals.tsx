import { createContext, useContext, useEffect, useRef, useState, type ReactNode } from 'react';
import { LiveUpdatesContext } from './liveUpdates';

/**
 * What a part of the page listens for: changes in the character's inbox, in the news of the signed-in network, of the
 * level of the character's Storage, or in the character's breach alerts.
 */
export type LiveSignal = 'inbox' | 'feed' | 'storage' | 'alerts';

/** Passes the signals of the one live connection on to whatever listens. */
class SignalBoard {
  private readonly listeners: Readonly<Record<LiveSignal, Set<() => void>>> = {
    inbox: new Set(),
    feed: new Set(),
    storage: new Set(),
    alerts: new Set(),
  };

  subscribe(signal: LiveSignal, listener: () => void): () => void {
    this.listeners[signal].add(listener);
    return () => {
      this.listeners[signal].delete(listener);
    };
  }

  send(signal: LiveSignal): void {
    [...this.listeners[signal]].forEach((listener) => listener());
  }
}

const SignalBoardContext = createContext<SignalBoard | null>(null);

function useSignalBoard(): SignalBoard {
  const board = useContext(SignalBoardContext);
  if (board === null) {
    throw new Error('Live signals need the signed-in frame around them.');
  }
  return board;
}

/** Lets everything inside share the signals of one `LiveConnection` (SPEC-61). */
export function LiveSignals({ children }: { readonly children: ReactNode }) {
  const [board] = useState(() => new SignalBoard());
  return <SignalBoardContext value={board}>{children}</SignalBoardContext>;
}

/**
 * Calls `onSignal` for each `signal`, also for the one the server sends each time the connection opens or comes back.
 */
export function useLiveSignal(signal: LiveSignal, onSignal: () => void): void {
  const board = useSignalBoard();
  const latest = useRef(onSignal);
  latest.current = onSignal;
  useEffect(() => board.subscribe(signal, () => latest.current()), [board, signal]);
}

/**
 * The device's one connection to the player live updates, open while it is mounted. When it closes, it asks for the
 * session to be checked: the frame leaves the page, and this connection with it, when the session has ended. Otherwise
 * it connects again.
 * @param address The live-updates link of the character session.
 * @param checkSession Reads the session again; resolves once the answer is known.
 */
export function LiveConnection({
  address,
  checkSession,
}: {
  readonly address: string;
  readonly checkSession: () => Promise<void>;
}) {
  const board = useSignalBoard();
  const { connect, retryDelayMs } = useContext(LiveUpdatesContext);
  const [round, setRound] = useState(0);

  useEffect(() => {
    let active = true;
    let retry: ReturnType<typeof setTimeout> | undefined;
    const connection = connect(address, {
      onInboxChanged: () => board.send('inbox'),
      onFeedChanged: () => board.send('feed'),
      onStorageChanged: () => board.send('storage'),
      onAlertsChanged: () => board.send('alerts'),
      onClosed: () => {
        void checkSession().then(() => {
          if (active) {
            retry = setTimeout(() => setRound((count) => count + 1), retryDelayMs);
          }
        });
      },
    });
    return () => {
      active = false;
      clearTimeout(retry);
      connection.stop();
    };
  }, [address, board, checkSession, connect, retryDelayMs, round]);

  return null;
}
