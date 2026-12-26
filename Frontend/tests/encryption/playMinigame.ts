import { fireEvent, screen } from '@testing-library/react';

const possibleKeys = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';

function progress(): HTMLProgressElement {
  return document.querySelector<HTMLProgressElement>('.hacking-progress progress')!;
}

/** Types every key in turn until all the hidden ones are found, as a player who hits every key does. */
export async function playMinigame(terminalName = 'Fictional terminal display') {
  const terminal = await screen.findByRole('group', { name: terminalName });
  const { max } = progress();
  // Each round over all the keys finds at least one.
  for (let round = 0; round < max; round++) {
    for (const key of possibleKeys) {
      if (terminal.isConnected && progress().value < max) {
        fireEvent.keyDown(terminal, { key });
      }
    }
  }
}
