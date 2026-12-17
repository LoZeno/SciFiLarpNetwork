import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, within } from 'storybook/test';
import type { MessageKey } from '../../src/i18n/messages';
import { CharacterHomePage } from '../../src/networks/CharacterHomePage';
import { characterHomePath, characterSessionEndedCode } from '../../src/networks/characterSession';
import { networkSelectionPath, networkSignInPath } from '../../src/networks/deviceNetworks';
import {
  failure,
  pending,
  type FakeApiScenario,
  type FakeNetwork,
} from '../fakeApi/FakeApiScenario';
import { playerStory, storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Character home',
  component: CharacterHomePage,
} satisfies Meta<typeof CharacterHomePage>;

export default meta;
type Story = StoryObj<typeof meta>;

const publicNet: FakeNetwork = { code: 'public', name: 'Public Net' };

function at(fakeApi: FakeApiScenario) {
  return playerStory({
    route: { path: `${networkSelectionPath}/:code/home`, url: characterHomePath(publicNet.code) },
    fakeApi: { device: [publicNet], ...fakeApi },
  });
}

async function expectText(context: StoryContext, key: MessageKey) {
  await expect(
    await within(context.canvasElement).findByText(storyText(context, key)),
  ).toBeVisible();
}

export const NetworkListLoading: Story = {
  parameters: at({ device: pending }),
  play: (context) => expectText(context, 'common.loading'),
};

export const SessionLoading: Story = {
  parameters: at({ session: pending }),
  play: async (context) => {
    await expect(
      await within(context.canvasElement).findByRole('heading', { name: publicNet.name }),
    ).toBeVisible();
  },
};

export const SessionFailed: Story = {
  parameters: at({ session: failure(500, 'errors.requestFailed') }),
  play: (context) => expectText(context, 'errors.requestFailed'),
};

export const SignedIn: Story = {
  parameters: at({}),
  play: async (context) => {
    await expect(
      await within(context.canvasElement).findByRole('heading', { name: 'Captain Kira' }),
    ).toBeVisible();
  },
};

async function signOut(context: StoryContext) {
  await userEvent.click(
    await within(context.canvasElement).findByRole('button', {
      name: storyText(context, 'networkSignIn.signOut'),
    }),
  );
}

export const SigningOut: Story = {
  parameters: at({ endSession: pending }),
  play: async (context) => {
    await signOut(context);
    await expectText(context, 'common.loading');
  },
};

export const SignOutFailed: Story = {
  parameters: at({ endSession: failure(500, 'errors.requestFailed') }),
  play: async (context) => {
    await signOut(context);
    await expectText(context, 'networkSignIn.signOutFailed');
  },
};

export const SignedOut: Story = {
  parameters: at({}),
  play: async (context) => {
    await signOut(context);
    await expect(
      await within(context.canvasElement).findByText(networkSignInPath(publicNet.code), {
        selector: 'code',
      }),
    ).toBeVisible();
  },
};

export const SessionEnded: Story = {
  parameters: at({ session: failure(401, characterSessionEndedCode) }),
  play: async (context) => {
    await expect(
      await within(context.canvasElement).findByText(networkSignInPath(publicNet.code), {
        selector: 'code',
      }),
    ).toBeVisible();
  },
};
