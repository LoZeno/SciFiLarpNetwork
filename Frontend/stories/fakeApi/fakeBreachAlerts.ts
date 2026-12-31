import { breachAlertsRelation } from '../../src/api/siren';
import type { BreachAlert, BreachFinding } from '../../src/breachAlerts/breachAlerts';
import type { Interruption } from './fakeContacts';
import { errorResponse, sirenResponse } from './sirenResources';

export const breachAlertsPath = '/api/v1/device/breach-alerts';

/** Offered on the session of a character with Access Cybersecurity. */
export const breachAlertsFeature = {
  relation: breachAlertsRelation,
  title: 'Breach alerts',
  href: breachAlertsPath,
};

export interface FakeBreachAlert extends BreachAlert {
  /** What tracking finds next, in this order. */
  readonly traces: readonly BreachFinding[];
  /** The device of a remote breach, which tracking its origin finds. */
  readonly hiddenOrigin: string | null;
}

/** An alert about the terminal in Cargo bay 3, new and not tracked yet. */
export function breachAlert(values: Partial<FakeBreachAlert> = {}): FakeBreachAlert {
  return {
    alertId: 'alert-1',
    originTargetId: null,
    terminalName: 'Cargo bay 3',
    raisedAtUtc: '2026-06-01T10:30:00Z',
    isNew: true,
    cooldownSeconds: null,
    origin: null,
    findings: [],
    traces: [],
    hiddenOrigin: null,
    ...values,
  };
}

/** An alert about a breach through a bridge, whose origin can be tracked too. */
export function remoteAlert(values: Partial<FakeBreachAlert> = {}): FakeBreachAlert {
  return breachAlert({
    originTargetId: 'origin-1',
    terminalName: null,
    hiddenOrigin: 'Hangar 7',
    ...values,
  });
}

export function finding(values: Partial<BreachFinding> = {}): BreachFinding {
  return {
    target: 'personalFile',
    nodeLabel: '#raven@public',
    name: 'Dock codes',
    actions: [{ action: 'opened', lastAtUtc: '2026-06-01T10:20:00Z' }],
    ...values,
  };
}

/** The breach alerts of the signed-in character, all about one hacker (SPEC-70). */
export class FakeBreachAlerts {
  private readonly interruptions = new Map<string, Interruption[]>();

  /** @param alerts Newest first. */
  constructor(private alerts: readonly FakeBreachAlert[] = []) {}

  /** Interrupts the next request with this method and route after the alerts address: `GET` or `POST /seen`. */
  interrupt(request: string, interruption: Interruption): this {
    this.interruptions.set(request, [...(this.interruptions.get(request) ?? []), interruption]);
    return this;
  }

  raise(alert: FakeBreachAlert): void {
    this.alerts = [alert, ...this.alerts];
  }

  /** Whether an alert is still new; the character may have seen it on another device. */
  isNew(alertId: string): boolean {
    return this.alerts.some((alert) => alert.alertId === alertId && alert.isNew);
  }

  seeElsewhere(): void {
    this.alerts = this.alerts.map((alert) => ({ ...alert, isNew: false }));
  }

  /** A tracking challenge of this target was won. */
  track(targetId: string): void {
    this.alerts = this.alerts.map((alert) => {
      const [next, ...traces] = alert.traces;
      if (alert.originTargetId === targetId) {
        return { ...alert, origin: alert.hiddenOrigin };
      }
      return alert.alertId === targetId && next !== undefined
        ? { ...alert, traces, findings: [next, ...alert.findings] }
        : alert;
    });
  }

  /** A failure blocks every alert about the same hacker. */
  coolDown(targetId: string, seconds: number): void {
    if (this.alerts.some((alert) => [alert.alertId, alert.originTargetId].includes(targetId))) {
      this.alerts = this.alerts.map((alert) => ({ ...alert, cooldownSeconds: seconds }));
    }
  }

  /** @throws a `TypeError`, as `fetch` does, when the request or its answer is lost. */
  answer(method: string, path: string, body: unknown): Response {
    const request = `${method} ${path.slice(breachAlertsPath.length)}`.trim();
    const interruption = this.interruptions.get(request)?.shift();
    if (typeof interruption === 'object') {
      return errorResponse(interruption.status, interruption.code);
    }
    if (interruption === 'requestLost') {
      throw new TypeError('Failed to fetch');
    }
    const answer = this.carryOut(request, body);
    if (interruption === 'answerLost') {
      throw new TypeError('Failed to fetch');
    }
    return answer;
  }

  private carryOut(request: string, body: unknown): Response {
    switch (request) {
      case 'GET':
        return sirenResponse(this.collection());
      case 'POST /seen': {
        const { alertIds } = body as { readonly alertIds: readonly string[] };
        this.alerts = this.alerts.map((alert) =>
          alertIds.includes(alert.alertId) ? { ...alert, isNew: false } : alert,
        );
        return new Response(null, { status: 204 });
      }
      default:
        return errorResponse(404, 'errors.notFound');
    }
  }

  private collection() {
    return {
      class: ['breach-alerts', 'collection'],
      properties: { newCount: this.alerts.filter(({ isNew }) => isNew).length },
      entities: this.alerts.map(({ traces: _traces, hiddenOrigin: _hiddenOrigin, ...shown }) => ({
        rel: ['urn:scifilarnetwork:rels:breach-alert'],
        class: ['breach-alert'],
        properties: withoutNulls(shown),
      })),
      links: [{ rel: ['self'], href: breachAlertsPath }],
      actions: [
        {
          name: 'mark-breach-alerts-seen',
          title: 'Mark as seen',
          href: `${breachAlertsPath}/seen`,
          method: 'POST',
          type: 'application/json',
          fields: [{ name: 'alertIds', type: 'hidden' }],
        },
      ],
    };
  }
}

/** The server leaves out what an alert does not have. */
function withoutNulls(values: object): Record<string, unknown> {
  return Object.fromEntries(Object.entries(values).filter(([, value]) => value !== null));
}
