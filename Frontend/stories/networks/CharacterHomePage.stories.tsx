import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, within } from 'storybook/test';
import type { MessageKey } from '../../src/i18n/messages';
import { CharacterHomePage } from '../../src/networks/CharacterHomePage';
import { characterHomePath, characterSessionEndedCode } from '../../src/networks/characterSession';
import { networkSelectionPath, networkSignInPath } from '../../src/networks/deviceNetworks';
import { unreadText } from '../../src/networks/unreadText';
import {
  failure,
  pending,
  type FakeApiScenario,
  type FakeNetwork,
} from '../fakeApi/FakeApiScenario';
import { mailboxFeature, receivedMessage } from '../fakeApi/fakeMailbox';
import { newsFeature, newsStory } from '../fakeApi/fakeNews';
import { playerStory, storyLocale, storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Character home',
  component: CharacterHomePage,
} satisfies Meta<typeof CharacterHomePage>;

export default meta;
type Story = StoryObj<typeof meta>;

const publicNet: FakeNetwork = { code: 'public', name: 'Public Net' };

function at(fakeApi: FakeApiScenario) {
  return playerStory({
    route: {
      isSignedInPage: true,
      path: `${networkSelectionPath}/:code/home`,
      url: characterHomePath(publicNet.code),
    },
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
    await expectText(context, 'characterHome.noFeatures');
  },
};

/** Made-up features, so these stories show the menu's look whatever features the client has. */
const sampleFeatures = ['Alpha', 'Beta', 'Gamma', 'Delta with a much longer name', 'Epsilon'].map(
  (title, index) => ({
    title,
    relation: `urn:scifilarnetwork:rels:sample-${index + 1}`,
    path: `sample-${index + 1}`,
  }),
);

const withFeatures = {
  args: { featureRoutes: sampleFeatures },
  parameters: at({
    session: {
      title: 'Captain',
      name: 'Kira',
      inboxAddress: '#kira@public',
      features: sampleFeatures,
    },
  }),
  play: async (context) => {
    await expect(
      await within(context.canvasElement).findByRole('link', { name: 'Alpha' }),
    ).toBeVisible();
  },
} satisfies Story;

export const WithFeatures: Story = withFeatures;

export const FeaturesFocused: Story = {
  ...withFeatures,
  parameters: { ...withFeatures.parameters, pseudo: { focusVisible: ['.feature-tile'] } },
};

export const FeaturesPressed: Story = {
  ...withFeatures,
  parameters: { ...withFeatures.parameters, pseudo: { active: ['.feature-tile'] } },
};

export const FeatureOpened: Story = {
  ...withFeatures,
  play: async (context) => {
    const canvas = within(context.canvasElement);
    await userEvent.click(await canvas.findByRole('link', { name: 'Alpha' }));
    await expect(
      await canvas.findByText('/networks/public/sample-1', { selector: 'code' }),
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

async function expectUnread(context: StoryContext, title: string, unread: number) {
  await expect(
    await within(context.canvasElement).findByRole('link', {
      name: unreadText(
        title,
        unread,
        (key) => storyText(context, key as MessageKey),
        storyLocale(context.globals),
      ),
    }),
  ).toBeVisible();
}

function withMessages(unread: number) {
  return {
    parameters: at({
      session: {
        title: 'Captain',
        name: 'Kira',
        inboxAddress: '#kira@public',
        features: [mailboxFeature],
      },
      mailbox: {
        messages: Array.from({ length: unread }, (_, index) =>
          receivedMessage({ messageId: `message-${index}`, title: `News ${index + 1}` }),
        ),
      },
    }),
    play: (context) => expectUnread(context, mailboxFeature.title, unread),
  } satisfies Story;
}

export const MessagesUnread: Story = withMessages(3);

export const MessagesNoUnread: Story = withMessages(0);

function withNews(unread: number) {
  return {
    parameters: at({
      session: { title: 'Captain', name: 'Kira', features: [newsFeature] },
      news: {
        stories: Array.from({ length: unread }, (_, index) =>
          newsStory({ storyId: `story-${index}`, title: `Story ${index + 1}` }),
        ),
      },
    }),
    play: (context) => expectUnread(context, newsFeature.title, unread),
  } satisfies Story;
}

export const NewsUnread: Story = withNews(3);

export const NewsNoUnread: Story = withNews(0);
