import { useState } from 'react';
import type { BreachedPlaceProps } from '../../src/breaches/BreachedNetworkPage';
import { HackingChallengeLayer } from '../../src/hacking/HackingChallengeLayer';
import { HudButton } from '../../src/hud/HudButton';
import { TitledPanel } from '../../src/hud/TitledPanel';
import { NoteForm, sampleTarget } from './HackingTargetPage';

/** Stands in for the places that later features bring: something to hack inside the breach, and a form with text. */
export function BreachTestPlace({ challengesHref, isLostAccess }: BreachedPlaceProps) {
  const [open, setOpen] = useState(false);
  return (
    <TitledPanel title="Test place" className="network-panel">
      <HudButton onClick={() => setOpen(true)}>Hack</HudButton>
      <NoteForm />
      <HackingChallengeLayer
        open={open}
        target={sampleTarget}
        challengesHref={challengesHref}
        isLostAccess={isLostAccess}
        onOpened={() => undefined}
        onClose={() => setOpen(false)}
        onGone={() => undefined}
      />
    </TitledPanel>
  );
}
