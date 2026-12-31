import { useEffect, useState, type ReactNode } from 'react';
import { HackingChallengeLayer, type HackedTarget } from '../hacking/HackingChallengeLayer';

/** What the list of nodes, and the tree of a Storage, need to play for something in them. */
export interface NodeHacking {
  /** No challenge panel is open or still finishing. */
  readonly isIdle: boolean;
  /** Counts the panels that have gone; each may have opened something, or made it wait. */
  readonly changes: number;
  /**
   * @param running The address of a challenge that already runs; `null` to start one.
   * @param onOpened The challenge was won, and the hacker is still there.
   */
  readonly play: (target: HackedTarget, running: string | null, onOpened: () => void) => void;
}

interface Challenge {
  readonly target: HackedTarget;
  readonly running: string | null;
  readonly onOpened: () => void;
}

/**
 * The challenge that opens a protected inbox or Storage (WEBFORM-16), or a locked folder or file (WEBFORM-11). The panel
 * stays in front of the page of `children` until the hacker closes it, so they see that they won before what is open
 * behind it.
 */
export function NodeChallenge({
  challengesHref,
  isLostAccess,
  children,
}: {
  readonly challengesHref: string;
  readonly isLostAccess: (code: string) => boolean;
  readonly children: (hacking: NodeHacking) => ReactNode;
}) {
  const [challenge, setChallenge] = useState<Challenge | null>(null);
  const [isPlaying, setIsPlaying] = useState(false);
  const [isGone, setIsGone] = useState(true);
  const [changes, setChanges] = useState(0);
  const [won, setWon] = useState<Challenge | null>(null);

  // Only once the panel has let go of its game, or going to the node would ask whether to give the game up.
  useEffect(() => {
    if (won !== null) {
      setWon(null);
      won.onOpened();
    }
  }, [won]);

  return (
    <>
      {children({
        isIdle: isGone && !isPlaying,
        changes,
        play: (target, running, onOpened) => {
          setChallenge({ target, running, onOpened });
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
          onOpened={() => setWon(challenge)}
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
