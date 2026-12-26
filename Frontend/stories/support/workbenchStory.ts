import type { StoryContext } from '@storybook/react-vite';
import { expect, userEvent, within } from 'storybook/test';
import type { MessageKey } from '../../src/i18n/messages';
import {
  blackSalt,
  nightRoot1,
  samplePickupCode,
  type FakeInputCard,
} from '../fakeApi/fakeWorkbench';
import { press } from './identifyCardStory';
import { storyText } from './playerStory';

/** Types a card's code at the bench, since a story has no camera. */
export async function enter(context: StoryContext, { code }: FakeInputCard) {
  await press(context, 'workbenches.typeCode');
  await userEvent.type(
    await within(context.canvasElement).findByLabelText(
      storyText(context, 'cardIdentification.code'),
    ),
    code,
  );
  await press(context, 'workbenches.addCard');
}

/** Puts cards on the bench, one after the other. */
export async function lay(context: StoryContext, cards: readonly FakeInputCard[]) {
  for (const card of cards) {
    await enter(context, card);
    await within(context.canvasElement).findAllByText(card.name);
    await within(context.canvasElement).findByRole('button', {
      name: storyText(context, 'workbenches.typeCode'),
    });
  }
}

/** Mixes these cards, two ingredients unless others are named. */
export async function make(
  context: StoryContext,
  cards: readonly FakeInputCard[] = [nightRoot1, blackSalt],
) {
  await lay(context, cards);
  await press(context, 'workbenches.make');
}

/** Waits for the text that an attempt ends with. */
export async function expectOutcome(context: StoryContext, key: MessageKey) {
  await expectEnd(context, storyText(context, key));
}

/** Waits for the pickup code of what was made. */
export function expectMade(context: StoryContext) {
  return expectEnd(context, samplePickupCode);
}

async function expectEnd(context: StoryContext, text: string) {
  await expect(
    await within(context.canvasElement).findByText(text, undefined, { timeout: 5000 }),
  ).toBeVisible();
}
