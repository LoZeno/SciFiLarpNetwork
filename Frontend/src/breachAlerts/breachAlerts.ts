import type { ApiClient } from '../api/client';
import type { SirenAction, SirenEntity } from '../api/siren';
import { unreadable } from '../identification/cardIdentification';
import { findAction } from '../networks/characterSession';

/** Something the hacker did to a thing, with the last time they did it. */
export interface FindingAction {
  /** Such as `opened` or `attachmentCopied`. */
  readonly action: string;
  readonly lastAtUtc: string;
}

/** Something the hacker touched, which this character found by tracking. */
export interface BreachFinding {
  /** Its kind, as in a hacking challenge, such as `personalFile`. */
  readonly target: string;
  /** The inbox or Storage it is in; `null` for one of those, and for a story. */
  readonly nodeLabel: string | null;
  readonly name: string;
  readonly actions: readonly FindingAction[];
}

/** An alert about a breach of the signed-in network (SPEC-70). */
export interface BreachAlert {
  readonly alertId: string;
  /** What to track for the origin of a remote breach; `null` for any other. */
  readonly originTargetId: string | null;
  /** The breached terminal; `null` for a remote breach, which nobody can name. */
  readonly terminalName: string | null;
  readonly raisedAtUtc: string;
  readonly isNew: boolean;
  /** How long a failure still blocks tracking; `null` for no wait. */
  readonly cooldownSeconds: number | null;
  /** The device a remote breach came from, once found. */
  readonly origin: string | null;
  readonly findings: readonly BreachFinding[];
}

export interface BreachAlertList {
  /** Newest first. */
  readonly alerts: readonly BreachAlert[];
  readonly markSeen: SirenAction;
}

export async function loadBreachAlerts(client: ApiClient, href: string): Promise<BreachAlertList> {
  const entity = await client.getResource(href);
  const markSeen = findAction(entity, 'mark-breach-alerts-seen');
  if (markSeen === null) {
    throw unreadable();
  }
  const alerts = (entity.entities ?? [])
    .filter((part) => part.class?.includes('breach-alert'))
    .map(readAlert);
  return { alerts, markSeen };
}

/** Tells the server that the character has seen these alerts, so that no device shows them as new. */
export async function markAlertsSeen(
  client: ApiClient,
  { markSeen }: BreachAlertList,
  alertIds: readonly string[],
): Promise<void> {
  await client.submitAction(markSeen, { alertIds }, { mayGiveUp: true });
}

export function alertText({ terminalName }: BreachAlert, t: (key: string) => string): string {
  return terminalName === null
    ? t('breachAlerts.unidentified')
    : t('breachAlerts.breached').replace('{0}', () => terminalName);
}

function readAlert({ properties }: SirenEntity): BreachAlert {
  const {
    alertId,
    originTargetId,
    terminalName,
    raisedAtUtc,
    isNew,
    cooldownSeconds,
    origin,
    findings,
  } = properties ?? {};
  if (typeof alertId !== 'string' || typeof raisedAtUtc !== 'string' || !Array.isArray(findings)) {
    throw unreadable();
  }
  return {
    alertId,
    originTargetId: textOrNone(originTargetId),
    terminalName: textOrNone(terminalName),
    raisedAtUtc,
    isNew: isNew === true,
    cooldownSeconds: typeof cooldownSeconds === 'number' ? cooldownSeconds : null,
    origin: textOrNone(origin),
    findings: (findings as readonly Readonly<Record<string, unknown>>[]).map(readFinding),
  };
}

function readFinding({
  target,
  nodeLabel,
  name,
  actions,
}: Readonly<Record<string, unknown>>): BreachFinding {
  if (typeof target !== 'string' || typeof name !== 'string' || !Array.isArray(actions)) {
    throw unreadable();
  }
  return {
    target,
    nodeLabel: textOrNone(nodeLabel),
    name,
    actions: actions as readonly FindingAction[],
  };
}

function textOrNone(value: unknown): string | null {
  return typeof value === 'string' ? value : null;
}
