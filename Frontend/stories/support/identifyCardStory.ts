import type { Parameters, StoryContext } from '@storybook/react-vite';
import { expect, userEvent, within } from 'storybook/test';
import type { MessageKey } from '../../src/i18n/messages';
import { networkSelectionPath } from '../../src/networks/deviceNetworks';
import type { FakeApiScenario, FakeCharacter, FakeNetwork } from '../fakeApi/FakeApiScenario';
import { playerStory, storyText } from './playerStory';

type SessionFeatures = NonNullable<FakeCharacter['features']>;

const publicNet: FakeNetwork = { code: 'public', name: 'Public Net' };

/** A story of a page that identifies cards, for a character whose session offers it. */
export function identifyCardStory(
  page: string,
  features: SessionFeatures,
  scenario: FakeApiScenario,
): Parameters {
  return playerStory({
    route: {
      path: `${networkSelectionPath}/:code/${page}`,
      isSignedInPage: true,
      url: `${networkSelectionPath}/${publicNet.code}/${page}`,
    },
    fakeApi: {
      device: [publicNet],
      session: { title: 'Captain', name: 'Kira', features },
      ...scenario,
    },
  });
}

export async function expectText(context: StoryContext, key: MessageKey) {
  await expect(
    await within(context.canvasElement).findByText(storyText(context, key)),
  ).toBeVisible();
}

/** Waits longer for the text, which comes after a wait of a second. */
export async function expectAfterWait(context: StoryContext, key: MessageKey) {
  await expect(
    await within(context.canvasElement).findByText(storyText(context, key), undefined, {
      timeout: 5000,
    }),
  ).toBeVisible();
}

export async function press(context: StoryContext, key: MessageKey) {
  await userEvent.click(
    await within(context.canvasElement).findByRole('button', { name: storyText(context, key) }),
  );
}

/** Types a card's code, since a story has no camera. */
export async function typeCode(context: StoryContext, code: string) {
  await press(context, 'cardIdentification.typeCode');
  await userEvent.type(
    await within(context.canvasElement).findByLabelText(
      storyText(context, 'cardIdentification.code'),
    ),
    code,
  );
  await press(context, 'cardIdentification.identify');
}
