import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import type { SirenAction } from '../api/siren';
import { useDatapadBeingRead } from '../datapads/openedDatapadView';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { HackingChallengeLayer, type HackedTarget } from '../hacking/HackingChallengeLayer';
import type { ChallengeTarget, TargetOutcome } from '../hacking/hackingChallenge';
import { RunningChallengeOffer } from '../hacking/RunningChallengeOffer';
import { useLocale } from '../i18n/LocaleProvider';
import { characterFeaturePath, datapadsPath } from '../networks/characterFeatures';
import { ComputerDatapadSection } from './ComputerDatapadSection';
import {
  datapadTargetKind,
  loadDatapadToHack,
  openDatapadToHack,
  targetIn,
  type HackedDatapad,
} from './hackedDatapad';
import { HackedDatapadTree } from './HackedDatapadTree';
import { useComputerDatapad } from './useComputerDatapad';

interface Challenge {
  readonly target: HackedTarget;
  /** The address of a challenge that already runs; `null` to start one. */
  readonly running: string | null;
}

/** **Hack a datapad** on the Computer screen (SPEC-37). */
export function DatapadHackingSection({
  open,
  maximumCodeLength,
  challengesHref,
  networkCode,
  changes,
  isLostAccess,
  onChanged,
}: {
  readonly open: SirenAction;
  readonly maximumCodeLength: number | undefined;
  readonly challengesHref: string;
  readonly networkCode: string;
  readonly changes: number;
  readonly isLostAccess: (code: string) => boolean;
  /** A challenge ended or was left. */
  readonly onChanged: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const navigate = useNavigate();
  const opened = useComputerDatapad<HackedDatapad>({
    memoryKey: 'computer.hackedDatapad',
    changes,
    read: (href) => loadDatapadToHack(client, href),
    isLostAccess,
  });
  const { datapad, view, setView } = opened;
  const [, setDatapadBeingRead] = useDatapadBeingRead();
  const [challenge, setChallenge] = useState<Challenge | null>(null);
  const [isPlaying, setIsPlaying] = useState(false);
  const [isGone, setIsGone] = useState(true);

  function play(target: HackedTarget | null, running: string | null) {
    if (target !== null) {
      setChallenge({ target, running });
      setIsGone(false);
      setIsPlaying(true);
    }
  }

  /** After the page was loaded again its datapad is not open any more, so the target has only the name of its kind. */
  function knownTarget(target: ChallengeTarget): HackedTarget | null {
    const kind = datapadTargetKind(target);
    return (
      (datapad === null ? null : targetIn(datapad, target)) ??
      (kind === null
        ? null
        : { ...target, name: t(`hackingTargets.${kind}`), level: null, takesPlug: true })
    );
  }

  function onGone(outcome: TargetOutcome) {
    setIsGone(true);
    if (outcome === 'opened' && challenge?.target.kind === 'datapadFolder') {
      const { id } = challenge.target;
      setView((current) =>
        current === null
          ? null
          : { ...current, openFolderIds: new Set([...current.openFolderIds, id]) },
      );
    }
    onChanged();
  }

  function read(fileId?: string) {
    if (datapad !== null && view !== null) {
      setDatapadBeingRead({
        ...view,
        href: datapad.readerHref,
        ...(fileId === undefined ? {} : { fileIdToRead: fileId }),
      });
      navigate(characterFeaturePath(networkCode, datapadsPath));
    }
  }

  return (
    <>
      <ComputerDatapadSection
        title={t('computer.hackDatapad')}
        help={t('computer.hackHelp')}
        notice={
          isGone &&
          !isPlaying && (
            <RunningChallengeOffer
              challengesHref={challengesHref}
              nameOf={(target) => knownTarget(target)?.name ?? null}
              isLostAccess={isLostAccess}
              onContinue={({ target, href }) => play(knownTarget(target), href)}
            />
          )
        }
        opened={opened}
        maximumCodeLength={maximumCodeLength}
        request={(code) => openDatapadToHack(client, open, code)}
        isLostAccess={isLostAccess}
      >
        {(shown, shownView) => (
          <HackedDatapadTree
            datapad={shown}
            view={shownView}
            onView={(change) => setView((current) => (current === null ? null : change(current)))}
            onHack={(target) => play(targetIn(shown, target), null)}
            onRead={read}
          />
        )}
      </ComputerDatapadSection>
      {challenge !== null && (
        <HackingChallengeLayer
          open={isPlaying}
          target={challenge.target}
          challengesHref={challengesHref}
          continued={challenge.running}
          isLostAccess={isLostAccess}
          onOpened={() => undefined}
          onClose={() => setIsPlaying(false)}
          onGone={onGone}
        />
      )}
    </>
  );
}
