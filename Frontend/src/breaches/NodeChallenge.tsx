import { useEffect, useRef, useState, type ReactNode } from 'react';
import { HackingChallengeLayer, type HackedTarget } from '../hacking/HackingChallengeLayer';

/** What the list of nodes needs to play for one of them. */
export interface NodeHacking {
  /** No challenge panel is open or still finishing. */
  readonly isIdle: boolean;
  /** Counts the panels that have gone; each may have opened a node, or made it wait. */
  readonly changes: number;
  /** @param running The address of a challenge that already runs; `null` to start one. */
  readonly play: (target: HackedTarget, running: string | null) => void;
}

interface Challenge {
  readonly target: HackedTarget;
  readonly running: string | null;
}

/**
 * The challenge that opens a protected inbox or Storage (WEBFORM-16). The panel stays in front of the page of `children`
 * until the hacker closes it, so they see that they won before the open node behind it.
 * @param onOpened A challenge was won, and the hacker is still there.
 */
export function NodeChallenge({
  challengesHref,
  isLostAccess,
  onOpened,
  children,
}: {
  readonly challengesHref: string;
  readonly isLostAccess: (code: string) => boolean;
  readonly onOpened: (nodeId: string) => void;
  readonly children: (hacking: NodeHacking) => ReactNode;
}) {
  const [challenge, setChallenge] = useState<Challenge | null>(null);
  const [isPlaying, setIsPlaying] = useState(false);
  const [isGone, setIsGone] = useState(true);
  const [changes, setChanges] = useState(0);
  const [openedId, setOpenedId] = useState<string | null>(null);
  const onOpenedRef = useRef(onOpened);
  onOpenedRef.current = onOpened;

  // Only once the panel has let go of its game, or going to the node would ask whether to give the game up.
  useEffect(() => {
    if (openedId !== null) {
      setOpenedId(null);
      onOpenedRef.current(openedId);
    }
  }, [openedId]);

  return (
    <>
      {children({
        isIdle: isGone && !isPlaying,
        changes,
        play: (target, running) => {
          setChallenge({ target, running });
          setIsGone(false);
          setIsPlaying(true);
        },
      })}
      {challenge !== null && (
        <HackingChallengeLayer
          open={isPlaying}
          target={challenge.target}
          challengesHref={challengesHref}
          continued={challenge.running}
          isLostAccess={isLostAccess}
          onOpened={() => setOpenedId(challenge.target.id)}
          onClose={() => setIsPlaying(false)}
          onGone={() => {
            setIsGone(true);
            setChanges((count) => count + 1);
          }}
        />
      )}
    </>
  );
}
