import { useState } from 'react';
import { hackingChallengesRelation } from '../../src/api/siren';
import {
  HackingChallengeLayer,
  type ChallengeWords,
  type HackedTarget,
} from '../../src/hacking/HackingChallengeLayer';
import type { TargetOutcome } from '../../src/hacking/hackingChallenge';
import { RunningChallengeOffer } from '../../src/hacking/RunningChallengeOffer';
import { HudButton } from '../../src/hud/HudButton';
import { HudField } from '../../src/hud/HudField';
import { TitledPanel } from '../../src/hud/TitledPanel';
import { characterLink } from '../../src/networks/characterSession';
import type { QrScanner } from '../../src/scanning/qrScanner';
import { useSignedInCharacter } from '../../src/signedIn/signedInCharacter';
import { useUnsavedText } from '../../src/signedIn/unsavedText';
import { useLostAccess } from '../../src/signedIn/useLostAccess';

export const sampleTarget: HackedTarget = {
  kind: 'datapad',
  id: '5b0f8a52-6c1e-4d0a-9a55-0f6a2f1f7c11',
  name: 'Captain’s datapad',
  level: null,
  takesPlug: true,
};

/** Stands in for a form on the page, whose text is not saved yet. */
function NoteForm() {
  const [note, setNote] = useState('');
  const [savedNote, setSavedNote] = useState('');
  useUnsavedText(note !== savedNote, {
    save: () => {
      setSavedNote(note);
      return Promise.resolve(true);
    },
    isSaving: () => false,
  });
  return (
    <HudField label="Note">
      <input type="text" value={note} onChange={(event) => setNote(event.target.value)} />
    </HudField>
  );
}

/** Stands in for the page of a feature that lets the player hack something, until there is a real one. */
export function HackingTargetPage({
  target = sampleTarget,
  otherTarget,
  hasNote = false,
  words,
  scanner,
  onOpened = () => undefined,
  onGone = () => undefined,
}: {
  readonly target?: HackedTarget;
  /** Adds a second button, for a page with more than one target. */
  readonly otherTarget?: HackedTarget;
  /** Adds a form, whose text the player can lose. */
  readonly hasNote?: boolean;
  readonly words?: ChallengeWords;
  readonly scanner?: QrScanner;
  readonly onOpened?: () => void;
  readonly onGone?: (outcome: TargetOutcome) => void;
}) {
  const character = useSignedInCharacter();
  const isLostAccess = useLostAccess(character.networkCode);
  const [open, setOpen] = useState(false);
  const [isGone, setIsGone] = useState(true);
  const [continued, setContinued] = useState<string | null>(null);
  const [hacked, setHacked] = useState(target);
  const challengesHref = characterLink(character, hackingChallengesRelation) ?? '';
  function openPanel(next: HackedTarget, running: string | null) {
    setHacked(next);
    setContinued(running);
    setIsGone(false);
    setOpen(true);
  }
  return (
    <TitledPanel title="Datapad" className="network-panel">
      {isGone && !open && (
        <RunningChallengeOffer
          challengesHref={challengesHref}
          nameOf={({ kind, id }) => (kind === target.kind && id === target.id ? target.name : null)}
          isLostAccess={isLostAccess}
          onContinue={({ href }) => openPanel(target, href)}
        />
      )}
      <HudButton variant="main" onClick={() => openPanel(target, null)}>
        Hack
      </HudButton>
      {otherTarget !== undefined && (
        <HudButton onClick={() => openPanel(otherTarget, null)}>Hack the other</HudButton>
      )}
      {hasNote && <NoteForm />}
      <HackingChallengeLayer
        open={open}
        target={hacked}
        challengesHref={challengesHref}
        continued={continued}
        {...(words === undefined ? {} : { words })}
        {...(scanner === undefined ? {} : { scanner })}
        isLostAccess={isLostAccess}
        onOpened={onOpened}
        onClose={() => setOpen(false)}
        onGone={(outcome) => {
          setIsGone(true);
          onGone(outcome);
        }}
      />
    </TitledPanel>
  );
}
