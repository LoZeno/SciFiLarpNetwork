import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { createContext, useContext, useEffect, useRef, useState } from 'react';
import type { ApiClient } from '../api/client';
import { resolveApiAddress } from '../device/deviceApi';
import { errorCodeOf } from '../networks/useDeviceNetworks';

/** What the player live-update connection tells the page; its signals are bare, with nothing about any message. */
export interface LiveHandlers {
  readonly onInboxChanged: () => void;
  /** The connection is open; signals sent before it are lost. */
  readonly onStarted: () => void;
  /** The connection came back by itself; signals sent while it was down are lost. */
  readonly onReconnected: () => void;
  /** The connection is gone for good, because the server closed it or could not be reached. */
  readonly onClosed: () => void;
}

export interface LiveConnection {
  stop(): void;
}

export interface LiveUpdates {
  readonly connect: (address: string, handlers: LiveHandlers) => LiveConnection;
  /** How long a closed connection waits before it is opened again, when the session is still valid. */
  readonly retryDelayMs: number;
}

const inboxChangedMethod = 'inboxChanged';
/** Signalled for the news feed, which row 73 builds; heard here only so the client does not warn about it. */
const feedChangedMethod = 'feedChanged';

/**
 * Connects to the player hub (WEBFORM-33). It is on the page's own origin, so the session cookies authenticate it and
 * it needs no access token.
 */
export function connectSignalR(address: string, handlers: LiveHandlers): LiveConnection {
  const target = resolveApiAddress(address);
  if (target === null) {
    return { stop: () => undefined };
  }
  let stopped = false;
  const unlessStopped = (handler: () => void) => () => {
    if (!stopped) {
      handler();
    }
  };
  const connection = new HubConnectionBuilder()
    .withUrl(target, { withCredentials: true })
    .withAutomaticReconnect()
    .configureLogging(LogLevel.Warning)
    .build();
  connection.on(inboxChangedMethod, unlessStopped(handlers.onInboxChanged));
  connection.on(feedChangedMethod, () => undefined);
  connection.onreconnected(unlessStopped(handlers.onReconnected));
  connection.onclose(unlessStopped(handlers.onClosed));
  connection.start().then(unlessStopped(handlers.onStarted), unlessStopped(handlers.onClosed));
  return {
    stop: () => {
      stopped = true;
      void connection.stop();
    },
  };
}

export const LiveUpdatesContext = createContext<LiveUpdates>({
  connect: connectSignalR,
  retryDelayMs: 5_000,
});

/**
 * Listens to the player live updates while the component is shown, and calls `onChanged` for each "inbox changed"
 * signal and once after every reconnect, because signals sent meanwhile are lost. When the connection closes, it
 * checks the character session: an ended one goes to the ended-session screen through `isLostAccess`, which drops
 * the session's memory; with a valid one it only connects again.
 * @param address The live-updates link; `null` until it is known.
 * @param sessionHref The character session, checked when the connection closes.
 */
export function useLiveUpdates(
  client: ApiClient,
  address: string | null,
  sessionHref: string | null,
  isLostAccess: (code: string) => boolean,
  onChanged: () => void,
): void {
  const { connect, retryDelayMs } = useContext(LiveUpdatesContext);
  const [round, setRound] = useState(0);
  const latest = useRef({ isLostAccess, onChanged });
  latest.current = { isLostAccess, onChanged };

  useEffect(() => {
    if (address === null) {
      return undefined;
    }
    let active = true;
    let retry: ReturnType<typeof setTimeout> | undefined;
    const changed = () => {
      if (active) {
        latest.current.onChanged();
      }
    };
    const connection = connect(address, {
      onInboxChanged: changed,
      onStarted: () => {
        if (round > 0) {
          changed();
        }
      },
      onReconnected: changed,
      onClosed: () => {
        void hasSessionEnded(client, sessionHref, latest.current.isLostAccess).then((ended) => {
          if (active && !ended) {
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
  }, [address, client, connect, retryDelayMs, round, sessionHref]);
}

async function hasSessionEnded(
  client: ApiClient,
  sessionHref: string | null,
  isLostAccess: (code: string) => boolean,
): Promise<boolean> {
  if (sessionHref === null) {
    return false;
  }
  try {
    await client.getResource(sessionHref);
    return false;
  } catch (error: unknown) {
    return isLostAccess(errorCodeOf(error));
  }
}
