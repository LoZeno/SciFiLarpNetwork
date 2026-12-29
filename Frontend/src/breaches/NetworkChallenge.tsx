import { useState, type ReactNode } from 'react';
import { HackingChallengeLayer } from '../hacking/HackingChallengeLayer';
import { RunningChallengeOffer } from '../hacking/RunningChallengeOffer';
import { HudButton } from '../hud/HudButton';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import type { DeviceNetwork } from '../networks/deviceNetworks';
import type { HackingSession } from './hackingSession';

/** What the server calls a network that is played for (CROSSCUT-03). */
const networkTargetKind = 'network';

/**
 * The challenge that opens a protected network. The panel stays in front of the page of `children` until the hacker
 * closes it, so they see that they won before the breached network behind it.
 * @param children Shows the page behind the panel, given the one that offers the challenge.
 * @param onChanged A challenge was won or left, so the session may have changed.
 */
export function NetworkChallenge({
  network,
  session: { networkId, challengesHref, protectionLevel },
  isLostAccess,
  onChanged,
  children,
}: {
  readonly network: DeviceNetwork;
  readonly session: HackingSession;
  readonly isLostAccess: (code: string) => boolean;
  readonly onChanged: () => void;
  readonly children: (offer: ReactNode) => ReactNode;
}) {
  const { t } = useLocale();
  const [isPlaying, setIsPlaying] = useState(false);
  const [isGone, setIsGone] = useState(true);
  const [running, setRunning] = useState<string | null>(null);

  function play(href: string | null) {
    setRunning(href);
    setIsGone(false);
    setIsPlaying(true);
  }

  return (
    <>
      {children(
        <TitledPanel title={t('networkSignIn.hackingAccess')} className="network-panel">
          {isGone && !isPlaying && (
            <RunningChallengeOffer
              challengesHref={challengesHref}
              nameOf={({ kind, id }) =>
                kind === networkTargetKind && id === networkId ? network.name : null
              }
              isLostAccess={isLostAccess}
              onContinue={({ href }) => play(href)}
            />
          )}
          <p>{t('breach.protected')}</p>
          <HudButton variant="main" onClick={() => play(null)}>
            {t('hacking.startChallenge')}
          </HudButton>
        </TitledPanel>,
      )}
      <HackingChallengeLayer
        open={isPlaying}
        target={{
          kind: networkTargetKind,
          id: networkId,
          name: network.name,
          level: protectionLevel,
          takesPlug: false,
        }}
        challengesHref={challengesHref}
        continued={running}
        isLostAccess={isLostAccess}
        onOpened={onChanged}
        onClose={() => setIsPlaying(false)}
        onGone={() => {
          setIsGone(true);
          onChanged();
        }}
      />
    </>
  );
}
