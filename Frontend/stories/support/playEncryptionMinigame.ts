import type { StoryContext } from '@storybook/react-vite';
import { fireEvent, waitFor, within } from 'storybook/test';
import { storyText } from './playerStory';

/** Types until the bar is full. Give the story a short minigame, since it is played in real time. */
export async function playEncryptionMinigame(context: StoryContext) {
  const page = within(context.canvasElement.ownerDocument.body);
  const terminal = await page.findByRole('group', { name: storyText(context, 'hacking.terminal') });
  const progress = page.getByRole<HTMLProgressElement>('progressbar', {
    name: storyText(context, 'encryption.progressLabel'),
  });
  await waitFor(
    async () => {
      await fireEvent.keyDown(terminal, { key: 'a' });
      if (progress.value < progress.max) {
        throw new Error('The bar is not full yet.');
      }
    },
    { interval: 100, timeout: 10_000 },
  );
}
