import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, waitFor, within } from 'storybook/test';
import { AboutPage } from '../../src/about/AboutPage';
import { aboutPath } from '../../src/about/serverAbout';
import type { MessageKey } from '../../src/i18n/messages';
import { characterHomePath, characterSessionEndedCode } from '../../src/networks/characterSession';
import { networkSelectionPath } from '../../src/networks/deviceNetworks';
import { failure, pending, type FakeApiScenario } from '../fakeApi/FakeApiScenario';
import { sampleServerVersion } from '../fakeApi/sirenResources';
import { playerStory, storyText } from '../support/playerStory';

const meta = {
  title: 'Player/About',
  component: AboutPage,
  args: { clientVersion: sampleServerVersion },
} satisfies Meta<typeof AboutPage>;

export default meta;
type Story = StoryObj<typeof meta>;

const nobodySignedIn = failure(401, characterSessionEndedCode);

function at(fakeApi: FakeApiScenario = {}) {
  return playerStory({
    route: { isSignedInPage: true, path: aboutPath, url: aboutPath },
    fakeApi: { session: nobodySignedIn, ...fakeApi },
  });
}

async function expectText(context: StoryContext, key: MessageKey) {
  await expect(
    await within(context.canvasElement).findByText(storyText(context, key)),
  ).toBeVisible();
}

export const Loading: Story = {
  parameters: at({ about: pending }),
  play: (context) => expectText(context, 'common.loading'),
};

export const SameRelease: Story = {
  parameters: at(),
  play: (context) => expectText(context, 'about.linksNeedInternet'),
};

export const DifferentReleases: Story = {
  args: { clientVersion: '0.2.0+abcdef1' },
  parameters: at(),
  play: (context) => expectText(context, 'about.versionMismatch'),
};

export const OlderServer: Story = {
  parameters: at({ about: 'beforeAbout' }),
  play: (context) => expectText(context, 'about.serverOlder'),
};

export const ServerUnavailable: Story = {
  parameters: at({ about: failure(500, 'errors.requestFailed') }),
  play: (context) => expectText(context, 'about.serverUnavailable'),
};

/** Opened from a page of the character, after that page has collapsed; opened directly it shows no character (SPEC-58). */
export const SignedIn: Story = {
  parameters: playerStory({
    route: {
      isSignedInPage: true,
      path: aboutPath,
      url: aboutPath,
      openedFrom: { path: `${networkSelectionPath}/:code/home`, url: characterHomePath('public') },
    },
    fakeApi: { session: { title: 'Captain', name: 'Kira' } },
  }),
  play: async (context) => {
    await expect(
      await within(context.canvasElement).findByRole('button', {
        name: storyText(context, 'navigation.heading'),
      }),
    ).toBeVisible();
    await waitFor(() =>
      expect(
        within(context.canvasElement).getByText(storyText(context, 'about.linksNeedInternet')),
      ).toBeVisible(),
    );
  },
};

export const LinksFocused: Story = {
  parameters: { ...at(), pseudo: { focusVisible: ['.about-links a'] } },
  play: (context) => expectText(context, 'about.linksNeedInternet'),
};

export const WentBack: Story = {
  parameters: at(),
  play: async (context) => {
    const canvas = within(context.canvasElement);
    await userEvent.click(
      await canvas.findByRole('button', { name: storyText(context, 'common.back') }),
    );
    await expect(await canvas.findByText(networkSelectionPath, { selector: 'code' })).toBeVisible();
  },
};
