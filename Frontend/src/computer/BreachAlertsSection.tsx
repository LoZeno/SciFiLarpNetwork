import { useEffect, useId, useState } from 'react';
import {
  alertText,
  markAlertsSeen,
  type BreachAlert,
  type BreachFinding,
} from '../breachAlerts/breachAlerts';
import { useBreachAlerts } from '../breachAlerts/useBreachAlerts';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { ChallengeCooldown } from '../hacking/ChallengeCooldown';
import { HackingChallengeLayer, type HackedTarget } from '../hacking/HackingChallengeLayer';
import type { ChallengeTarget } from '../hacking/hackingChallenge';
import { RunningChallengeOffer } from '../hacking/RunningChallengeOffer';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { formatDateTime, useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';

const trackedHackerKind = 'trackedHacker';

interface Challenge {
  readonly target: HackedTarget;
  /** The address of a challenge that already runs; `null` to start one. */
  readonly running: string | null;
}

interface TrackingChoice {
  readonly label: string;
  readonly target: HackedTarget;
}

function trackingOf(id: string, name: string): HackedTarget {
  return { kind: trackedHackerKind, id, name, level: null, takesPlug: false };
}

/** What the player can look for: only a remote breach has an origin to track. */
function choicesOf(alert: BreachAlert, t: (key: string) => string): readonly TrackingChoice[] {
  if (alert.originTargetId === null) {
    return [
      { label: t('breachAlerts.track'), target: trackingOf(alert.alertId, alertText(alert, t)) },
    ];
  }
  const things = t('breachAlerts.trackThings');
  const origin = t('breachAlerts.trackOrigin');
  return [
    { label: things, target: trackingOf(alert.alertId, things) },
    { label: origin, target: trackingOf(alert.originTargetId, origin) },
  ];
}

/** **Breach alerts** on the Computer screen: what the character noticed, and what they found by tracking (SPEC-70). */
export function BreachAlertsSection({
  href,
  challengesHref,
  isLostAccess,
}: {
  readonly href: string;
  readonly challengesHref: string;
  readonly isLostAccess: (code: string) => boolean;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const { last, reading, failure, reload } = useBreachAlerts(client, href, isLostAccess);
  /** The alerts that were new when the page opened, which stay marked while the player looks at them. */
  const [seenHere, setSeenHere] = useState<ReadonlySet<string> | null>(null);
  const [challenge, setChallenge] = useState<Challenge | null>(null);
  const [isPlaying, setIsPlaying] = useState(false);
  const [isGone, setIsGone] = useState(true);

  useEffect(() => {
    if (last === null || seenHere !== null) {
      return;
    }
    // An alert that comes later stays new, so the notice in the top bar does not vanish as soon as it opens.
    const ids = last.alerts.filter(({ isNew }) => isNew).map(({ alertId }) => alertId);
    setSeenHere(new Set(ids));
    if (ids.length > 0) {
      markAlertsSeen(client, last, ids).catch(() => undefined);
    }
  }, [client, last, seenHere]);

  function play(target: HackedTarget, running: string | null) {
    setChallenge({ target, running });
    setIsGone(false);
    setIsPlaying(true);
  }

  /** After the page was loaded again the list may not be there yet, so the target has only the name of its kind. */
  function knownTarget({ kind, id }: ChallengeTarget): HackedTarget | null {
    if (kind !== trackedHackerKind) {
      return null;
    }
    const known = (last?.alerts ?? [])
      .flatMap((alert) => choicesOf(alert, t))
      .find(({ target }) => target.id === id);
    return known?.target ?? trackingOf(id, t('hackingTargets.trackedHacker'));
  }

  return (
    <section className="hud-stack" aria-label={t('breachAlerts.title')}>
      <h3>{t('breachAlerts.title')}</h3>
      {isGone && !isPlaying && (
        <RunningChallengeOffer
          challengesHref={challengesHref}
          nameOf={(target) => knownTarget(target)?.name ?? null}
          isLostAccess={isLostAccess}
          onContinue={({ target, href: running }) => {
            const known = knownTarget(target);
            if (known !== null) {
              play(known, running);
            }
          }}
        />
      )}
      {failure !== null && <LoadFailure code={failure} onRetry={reload} />}
      {failure === null && last === null && <LoadingLine />}
      {last?.alerts.length === 0 && <p role="status">{t('breachAlerts.none')}</p>}
      {last !== null && last.alerts.length > 0 && (
        <ul className="alert-list hud-arrivals" aria-label={t('breachAlerts.title')}>
          {last.alerts.map((alert) => (
            <AlertRow
              key={alert.alertId}
              alert={alert}
              isNew={alert.isNew || seenHere?.has(alert.alertId) === true}
              reading={reading}
              onTrack={(target) => play(target, null)}
            />
          ))}
        </ul>
      )}
      {challenge !== null && (
        <HackingChallengeLayer
          open={isPlaying}
          target={challenge.target}
          challengesHref={challengesHref}
          continued={challenge.running}
          words={{
            title: t('breachAlerts.tracking'),
            succeeded: t('breachAlerts.trackSucceeded'),
            failed: t('breachAlerts.trackFailed'),
          }}
          isLostAccess={isLostAccess}
          onOpened={() => undefined}
          onClose={() => setIsPlaying(false)}
          onGone={() => {
            setIsGone(true);
            reload();
          }}
        />
      )}
    </section>
  );
}

function AlertRow({
  alert,
  isNew,
  reading,
  onTrack,
}: {
  readonly alert: BreachAlert;
  readonly isNew: boolean;
  readonly reading: number;
  readonly onTrack: (target: HackedTarget) => void;
}) {
  const { t, locale } = useLocale();
  const headingId = useId();
  const [waitedOutReading, setWaitedOutReading] = useState<number | null>(null);
  const { origin, findings, raisedAtUtc } = alert;
  const cooldownSeconds = waitedOutReading === reading ? null : alert.cooldownSeconds;
  return (
    <li className="alert-row hud-cut hud-frame hud-inset">
      <div className="alert-row-heading">
        <h4 id={headingId}>{alertText(alert, t)}</h4>
        {isNew && <span className="mailbox-unread-mark">{t('breachAlerts.isNew')}</span>}
        <time dateTime={raisedAtUtc}>{formatDateTime(new Date(raisedAtUtc), locale)}</time>
      </div>
      {origin !== null && <p>{t('breachAlerts.origin').replace('{0}', () => origin)}</p>}
      {findings.length > 0 && (
        <>
          <h5>{t('breachAlerts.found')}</h5>
          <ul className="finding-list">
            {findings.map((finding, index) => (
              // The same thing can be found again, and new findings only ever come first.
              <FindingRow key={findings.length - index} finding={finding} />
            ))}
          </ul>
        </>
      )}
      {cooldownSeconds !== null && (
        // A wait that the server still rounds up to a second starts again with each answer.
        <ChallengeCooldown
          key={reading}
          seconds={cooldownSeconds}
          onOver={() => setWaitedOutReading(reading)}
        />
      )}
      <div className="form-buttons">
        {choicesOf(alert, t).map(({ label, target }) => (
          <HudButton
            key={target.id}
            aria-describedby={headingId}
            disabled={cooldownSeconds !== null}
            onClick={() => onTrack(target)}
          >
            {label}
          </HudButton>
        ))}
      </div>
    </li>
  );
}

function FindingRow({
  finding: { target, nodeLabel, name, actions },
}: {
  readonly finding: BreachFinding;
}) {
  const { t, locale } = useLocale();
  return (
    <li>
      <span className="finding-name">{name}</span>
      <span className="finding-kind">{t(`hackingTargets.${target}`)}</span>
      {nodeLabel !== null && (
        <span className="finding-place">
          {t('breachAlerts.inNode').replace('{0}', () => nodeLabel)}
        </span>
      )}
      <ul className="finding-actions">
        {actions.map(({ action, lastAtUtc }) => (
          <li key={action}>
            {t('breachAlerts.actionAt')
              .replace('{0}', t(`breachAlerts.action.${action}`))
              .replace('{1}', formatDateTime(new Date(lastAtUtc), locale))}
          </li>
        ))}
      </ul>
    </li>
  );
}
