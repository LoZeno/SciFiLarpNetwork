import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, within } from 'storybook/test';
import { deviceRegistrationPath } from '../../src/device/deviceApi';
import { networkSelectionPath, networkSignInPath } from '../../src/networks/deviceNetworks';
import { NetworkSelectionPage } from '../../src/networks/NetworkSelectionPage';
import { networkThemes } from '../../src/themes/networkThemes';
import { failure, pending, type FakeApiScenario } from '../fakeApi/FakeApiScenario';
import { sampleNetworks } from '../fakeApi/fakeApiHandlers';
import { playerStory, storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Network selection',
  component: NetworkSelectionPage,
} satisfies Meta<typeof NetworkSelectionPage>;

export default meta;
type Story = StoryObj<typeof meta>;

function at(fakeApi: FakeApiScenario) {
  return playerStory({
    route: { path: networkSelectionPath, url: networkSelectionPath },
    fakeApi,
  });
}

async function expectTiles(context: StoryContext, names: readonly string[]) {
  const tiles = await within(await within(context.canvasElement).findByRole('main')).findAllByRole(
    'link',
  );
  await expect(tiles.map((link) => link.textContent)).toEqual(names);
}

async function expectWentTo(context: StoryContext, path: string) {
  await expect(
    await within(context.canvasElement).findByText(path, { selector: 'code' }),
  ).toBeVisible();
}

export const Loading: Story = {
  parameters: at({ device: pending }),
  play: async (context) => {
    await expect(
      await within(context.canvasElement).findByText(storyText(context, 'common.loading')),
    ).toBeVisible();
  },
};

export const LoadFailed: Story = {
  parameters: at({ device: failure(500, 'errors.requestFailed') }),
  play: async (context) => {
    await expect(
      await within(context.canvasElement).findByRole('button', {
        name: storyText(context, 'common.retry'),
      }),
    ).toBeVisible();
  },
};

export const NoNetworks: Story = {
  parameters: at({ device: [] }),
  play: async (context) => {
    await expect(
      await within(context.canvasElement).findByText(
        storyText(context, 'networkSelection.noNetworks'),
      ),
    ).toBeVisible();
  },
};

export const SeveralNetworks: Story = {
  parameters: at({ device: sampleNetworks }),
  play: (context) =>
    expectTiles(
      context,
      sampleNetworks.map((network) => network.name),
    ),
};

const everyTheme = networkThemes.map((theme) => ({
  code: theme.name,
  name: `${theme.name[0]?.toUpperCase() ?? ''}${theme.name.slice(1)} Net`,
  theme: theme.name,
}));

const expectEveryThemeTiles = (context: StoryContext) =>
  expectTiles(
    context,
    everyTheme.map((network) => network.name),
  );

/** Keeps one tile in each theme, whatever the toolbar says. */
export const EveryTheme: Story = {
  parameters: at({ device: everyTheme }),
  play: expectEveryThemeTiles,
};

/** Every theme's tile with keyboard focus, whatever the toolbar says. */
export const EveryThemeFocused: Story = {
  parameters: { ...at({ device: everyTheme }), pseudo: { focusVisible: ['.network-tile'] } },
  play: expectEveryThemeTiles,
};

/** Every theme's tile pressed, whatever the toolbar says. */
export const EveryThemePressed: Story = {
  parameters: { ...at({ device: everyTheme }), pseudo: { active: ['.network-tile'] } },
  play: expectEveryThemeTiles,
};

export const UploadedBackground: Story = {
  parameters: at({
    device: [{ code: 'outpost', name: 'Outpost Relay', backgroundImage: true }, ...sampleNetworks],
  }),
  play: (context) =>
    expectTiles(context, ['Outpost Relay', ...sampleNetworks.map((network) => network.name)]),
};

export const OneNetwork: Story = {
  parameters: at({ device: [{ code: 'public', name: 'Public Net' }] }),
  play: (context) => expectWentTo(context, networkSignInPath('public')),
};

export const DeviceNotRegistered: Story = {
  parameters: at({ device: 'notRegistered' }),
  play: (context) => expectWentTo(context, deviceRegistrationPath),
};
