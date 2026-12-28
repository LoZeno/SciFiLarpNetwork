import { useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import type { SirenAction } from '../api/siren';
import { useLoad } from '../api/useLoad';
import { datapadNoLongerWorksCode } from '../datapads/datapads';
import {
  firstView,
  useDatapadBeingRead,
  type OpenedDatapadView,
} from '../datapads/openedDatapadView';
import { ReadOnlyMark } from '../datapads/ReadOnlyMark';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { HackingChallengeLayer, type HackedTarget } from '../hacking/HackingChallengeLayer';
import type { ChallengeTarget, TargetOutcome } from '../hacking/hackingChallenge';
import { RunningChallengeOffer } from '../hacking/RunningChallengeOffer';
import { LoadingLine } from '../hud/Crt';
import { focusQuietly } from '../hud/focusPanel';
import { HudButton } from '../hud/HudButton';
import { useLocale } from '../i18n/LocaleProvider';
import { characterFeaturePath, datapadsPath } from '../networks/characterFeatures';
import { LoadFailure } from '../networks/PlayerShell';
import { CodeEntry } from '../scanning/CodeEntry';
import { useSessionState } from '../signedIn/sessionMemory';
import {
  datapadTargetKind,
  loadDatapadToHack,
  openDatapadToHack,
  targetIn,
  type HackedDatapad,
} from './hackedDatapad';
import { HackedDatapadTree } from './HackedDatapadTree';

const words = {
  scan: 'datapadReader.scan',
  type: 'networkSignIn.typeCode',
  field: 'datapads.accessCode',
  submit: 'datapadReader.open',
} as const;

interface Challenge {
  readonly target: HackedTarget;
  /** The address of a challenge that already runs; `null` to start one. */
  readonly running: string | null;
}

/**
 * **Hack a datapad** on the Computer screen (SPEC-37). The datapad stays there for the session, so the player finds it
 * again after reading a file on the Datapads screen.
 */
export function DatapadHackingSection({
  open,
  maximumCodeLength,
  challengesHref,
  networkCode,
  isLostAccess,
}: {
  readonly open: SirenAction;
  readonly maximumCodeLength: number | undefined;
  readonly challengesHref: string;
  readonly networkCode: string;
  readonly isLostAccess: (code: string) => boolean;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const navigate = useNavigate();
  const [view, setView] = useSessionState<OpenedDatapadView | null>(
    'computer.hackedDatapad',
    () => null,
  );
  const [, setDatapadBeingRead] = useDatapadBeingRead();
  const [hasStopped, setHasStopped] = useState(false);
  const [challenge, setChallenge] = useState<Challenge | null>(null);
  const [isPlaying, setIsPlaying] = useState(false);
  const [isGone, setIsGone] = useState(true);
  const [attempt, setAttempt] = useState(0);
  /** The datapad as last read, also while it is read again. */
  const last = useRef<HackedDatapad | null>(null);
  /** The datapad as the server sent it when it was opened, so it is not read twice. */
  const answered = useRef<HackedDatapad | null>(null);
  const heading = useRef<HTMLHeadingElement>(null);
  const load = useLoad(async () => {
    const fresh = answered.current;
    answered.current = null;
    if (view === null || fresh?.href === view.href) {
      return fresh;
    }
    return loadDatapadToHack(client, view.href);
  }, attempt);
  if (load.state === 'loaded') {
    last.current = load.value;
  }
  const datapad = view !== null && last.current?.href === view.href ? last.current : null;
  const failedCode = load.state === 'failed' ? load.code : null;
  const readAgain = () => setAttempt((count) => count + 1);

  function onFailed(code: string) {
    if (code === datapadNoLongerWorksCode) {
      setHasStopped(true);
      setView(null);
    } else {
      isLostAccess(code);
    }
  }

  const onFailedRef = useRef(onFailed);
  onFailedRef.current = onFailed;

  useEffect(() => {
    if (failedCode !== null) {
      onFailedRef.current(failedCode);
    }
  }, [failedCode]);

  function show(opened: HackedDatapad) {
    answered.current = opened;
    last.current = opened;
    setHasStopped(false);
    setView(firstView(opened.href));
    readAgain();
  }

  // The tree takes the place of the button that opened it, so without this the keyboard focus would be lost.
  const wasOpen = useRef(view !== null);
  useEffect(() => {
    if (datapad !== null && !wasOpen.current && heading.current !== null) {
      focusQuietly(heading.current);
    }
    wasOpen.current = view !== null;
  }, [datapad, view]);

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
    readAgain();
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
      <h3>{t('computer.hackDatapad')}</h3>
      {isGone && !isPlaying && (
        <RunningChallengeOffer
          challengesHref={challengesHref}
          nameOf={(target) => knownTarget(target)?.name ?? null}
          isLostAccess={isLostAccess}
          onContinue={({ target, href }) => play(knownTarget(target), href)}
        />
      )}
      {view === null ? (
        <>
          <p>{t('computer.hackHelp')}</p>
          <CodeEntry
            words={words}
            maximumLength={maximumCodeLength}
            firstFailure={hasStopped ? datapadNoLongerWorksCode : null}
            request={(code) => openDatapadToHack(client, open, code)}
            isLostAccess={isLostAccess}
            onAnswered={show}
          />
        </>
      ) : (
        <>
          {load.state === 'failed' ? (
            <LoadFailure code={load.code} onRetry={readAgain} />
          ) : datapad === null ? (
            <LoadingLine />
          ) : (
            <>
              <h4 ref={heading}>{datapad.name}</h4>
              <ReadOnlyMark datapad={datapad} />
              <HackedDatapadTree
                datapad={datapad}
                view={view}
                onView={(change) =>
                  setView((current) => (current === null ? null : change(current)))
                }
                onHack={(target) => play(targetIn(datapad, target), null)}
                onRead={read}
              />
            </>
          )}
          <HudButton
            onClick={() => {
              setHasStopped(false);
              setView(null);
            }}
          >
            {t('datapadReader.openAnother')}
          </HudButton>
        </>
      )}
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
