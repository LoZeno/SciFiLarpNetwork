import { fireEvent, screen } from '@testing-library/react';
import { vi } from 'vitest';

/** Presses keys, one each second of a clock of its own, until the bar is full. */
export async function playMinigame(terminalName = 'Fictional terminal display') {
  const terminal = await screen.findByRole('group', { name: terminalName });
  const progress = document.querySelector<HTMLProgressElement>('.hacking-progress progress')!;
  let now = performance.now();
  const clock = vi.spyOn(performance, 'now').mockImplementation(() => now);
  const keys = progress.max;
  for (let key = 0; key < keys; key++) {
    now += 1_000;
    fireEvent.keyDown(terminal, { key: 'a' });
  }
  clock.mockRestore();
}
