import type { StoryContext } from '@storybook/react-vite';
import { fireEvent, within } from 'storybook/test';
import { storyText } from './playerStory';

const possibleKeys = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';

/** Types every key in turn until all the hidden ones are found. */
export async function playEncryptionMinigame(context: StoryContext) {
  const page = within(context.canvasElement.ownerDocument.body);
  const terminal = await page.findByRole('group', { name: storyText(context, 'hacking.terminal') });
  const progress = page.getByRole<HTMLProgressElement>('progressbar', {
    name: storyText(context, 'encryption.progressLabel'),
  });
  // Each round over all the keys finds at least one.
  for (let round = 0; round < progress.max; round++) {
    for (const key of possibleKeys) {
      if (terminal.isConnected && progress.value < progress.max) {
        await fireEvent.keyDown(terminal, { key });
      }
    }
  }
}
