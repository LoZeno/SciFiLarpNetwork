import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, within } from 'storybook/test';
import { ContactsPage } from '../../src/contacts/ContactsPage';
import { characterFeatureRoutes } from '../../src/networks/characterFeatures';
import { networkSelectionPath } from '../../src/networks/deviceNetworks';
import { pending } from '../fakeApi/FakeApiScenario';
import { contactsFeature, sampleContact } from '../fakeApi/fakeContacts';
import { playerStory, storyText } from '../support/playerStory';

/** The frame reads `featureRoutes` from the story, so a story can show more areas than the client has pages for. */
const meta = {
  title: 'Player/Navigation pane',
  component: ContactsPage,
  args: { featureRoutes: characterFeatureRoutes },
} satisfies Meta<typeof ContactsPage & { featureRoutes?: typeof characterFeatureRoutes }>;

export default meta;
type Story = StoryObj<typeof meta>;

const manyFeatures = Array.from({ length: 13 }, (_, index) => ({
  title: `Sample area ${index + 1}`,
  relation: `urn:scifilarnetwork:rels:sample-${index + 1}`,
  path: `sample-${index + 1}`,
  href: '/api/v1/sample',
}));

function at(features = [contactsFeature], isLoading = false) {
  return playerStory({
    route: {
      isSignedInPage: true,
      path: `${networkSelectionPath}/:code/contacts`,
      url: `${networkSelectionPath}/public/contacts`,
    },
    fakeApi: {
      device: [{ code: 'public', name: 'Public Net' }],
      session: isLoading
        ? pending
        : { title: 'Captain', name: 'Kira', inboxAddress: '#kira@public', features },
      contacts: { stored: [sampleContact({ notes: 'Owes me 200 credits.' })] },
    },
  });
}

function navigationButton(context: StoryContext) {
  return within(context.canvasElement).findByRole('button', {
    name: storyText(context, 'navigation.heading'),
  });
}

async function openPane(context: StoryContext) {
  const button = await navigationButton(context);
  button.focus();
  await userEvent.keyboard('{Enter}');
}

function homeArea(context: StoryContext) {
  return within(context.canvasElement).findByRole('link', {
    name: storyText(context, 'navigation.home'),
  });
}

async function openVex(context: StoryContext) {
  const canvas = within(context.canvasElement);
  await userEvent.click(await canvas.findByRole('button', { name: /^Vex/ }));
  await expect(await canvas.findByRole('heading', { name: 'Vex' })).toBeVisible();
}

export const Closed: Story = {
  parameters: at(),
  play: async (context) => {
    await expect(await navigationButton(context)).toHaveAttribute('aria-expanded', 'false');
  },
};

export const Open: Story = {
  parameters: at(),
  play: async (context) => {
    await openPane(context);
    await expect(await homeArea(context)).toBeInTheDocument();
  },
};

export const FifteenAreas: Story = {
  args: { featureRoutes: [...characterFeatureRoutes, ...manyFeatures] },
  parameters: at([contactsFeature, ...manyFeatures]),
  play: async (context) => {
    await openPane(context);
    await homeArea(context);
    await expect(
      within(context.canvasElement).getByRole('navigation').querySelectorAll('a'),
    ).toHaveLength(15);
  },
};

export const PanelInFront: Story = {
  parameters: at(),
  play: openVex,
};

export const PaneOverPanelInFront: Story = {
  parameters: at(),
  play: async (context) => {
    await openVex(context);
    await openPane(context);
    await expect(context.canvasElement.querySelector('.front-layer')).toHaveClass('dimmed');
  },
};

export const LoadingLine: Story = {
  parameters: at([], true),
  play: async (context) => {
    await expect(
      await within(context.canvasElement).findByText(storyText(context, 'common.loading')),
    ).toBeInTheDocument();
  },
};
