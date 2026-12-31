import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { createContext } from 'react';
import { resolveApiAddress } from '../device/deviceApi';

/**
 * What the player live-update connection tells the client; its signals are bare, with nothing about what changed. The
 * server also sends one of each when a connection opens or comes back, because signals sent before that are lost.
 */
export interface LiveHandlers {
  readonly onInboxChanged: () => void;
  readonly onFeedChanged: () => void;
  /** The level of the character's Storage changed. */
  readonly onStorageChanged: () => void;
  /** The character got a breach alert, saw one, or found something by tracking. */
  readonly onAlertsChanged: () => void;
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
const feedChangedMethod = 'feedChanged';
const storageChangedMethod = 'storageChanged';
const alertsChangedMethod = 'alertsChanged';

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
  connection.on(feedChangedMethod, unlessStopped(handlers.onFeedChanged));
  connection.on(storageChangedMethod, unlessStopped(handlers.onStorageChanged));
  connection.on(alertsChangedMethod, unlessStopped(handlers.onAlertsChanged));
  connection.onclose(unlessStopped(handlers.onClosed));
  connection.start().catch(unlessStopped(handlers.onClosed));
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
