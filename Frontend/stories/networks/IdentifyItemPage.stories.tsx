import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, fireEvent, userEvent, waitFor, within } from 'storybook/test';
import type { MessageKey } from '../../src/i18n/messages';
import { IdentifyItemPage } from '../../src/items/IdentifyItemPage';
import { networkSelectionPath } from '../../src/networks/deviceNetworks';
import { failure, type FakeItemsScenario, type FakeNetwork } from '../fakeApi/FakeApiScenario';
import { itemQrCode, sampleQrCode } from '../fakeApi/fakeDatapads';
import { itemIdentificationFeature, sampleItem, type FakeItem } from '../fakeApi/fakeItems';
import { playerStory, storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Identify item',
  component: IdentifyItemPage,
} satisfies Meta<typeof IdentifyItemPage>;

export default meta;
type Story = StoryObj<typeof meta>;

const publicNet: FakeNetwork = { code: 'public', name: 'Public Net' };

function at(item: Partial<FakeItem> = {}, scenario: FakeItemsScenario = {}) {
  return playerStory({
    route: {
      path: `${networkSelectionPath}/:code/identify-item`,
      isSignedInPage: true,
      url: `${networkSelectionPath}/${publicNet.code}/identify-item`,
    },
    fakeApi: {
      device: [publicNet],
      session: { title: 'Captain', name: 'Kira', features: [itemIdentificationFeature] },
      items: { stored: [sampleItem(item)], ...scenario },
    },
  });
}

async function expectText(context: StoryContext, key: MessageKey) {
  await expect(
    await within(context.canvasElement).findByText(storyText(context, key)),
  ).toBeVisible();
}

async function press(context: StoryContext, key: MessageKey) {
  await userEvent.click(
    await within(context.canvasElement).findByRole('button', { name: storyText(context, key) }),
  );
}

/** Reads a card with a scanner that works as a keyboard, since a story has no camera. */
async function read(context: StoryContext, code = itemQrCode) {
  await press(context, 'itemIdentification.scan');
  await userEvent.type(
    await within(context.canvasElement).findByLabelText(storyText(context, 'scanner.scannerInput')),
    code,
  );
  await press(context, 'scanner.useCode');
}

export const Ready: Story = {
  parameters: at(),
  play: (context) => expectText(context, 'itemIdentification.scan'),
};

export const ScannerOpen: Story = {
  parameters: at(),
  play: async (context) => {
    await press(context, 'itemIdentification.scan');
    await expectText(context, 'scanner.scannerInput');
  },
};

export const Identified: Story = {
  parameters: at(),
  play: async (context) => {
    await read(context);
    await expect(
      await within(context.canvasElement).findByRole('img', { name: 'Medkit' }),
    ).toBeVisible();
  },
};

export const UsedUp: Story = {
  parameters: at({ isCardActive: false }),
  play: async (context) => {
    await read(context);
    await expectText(context, 'itemIdentification.usedUp');
  },
};

export const OnlyNameAndType: Story = {
  parameters: at({
    description: undefined,
    effect: undefined,
    charges: undefined,
    expiresOn: undefined,
    imageId: undefined,
  }),
  play: async (context) => {
    await read(context);
    await expect(await within(context.canvasElement).findByText('Tool')).toBeVisible();
  },
};

/**
 * The picture's file is gone: the item is shown without it. It has its own identifier, since the browser keeps the
 * picture that another story loaded.
 */
export const PictureMissing: Story = {
  parameters: at({ imageId: 'image-missing' }, { picturesMissing: true }),
  play: async (context) => {
    await read(context);
    const canvas = within(context.canvasElement);
    await canvas.findByText('Tool');
    if (navigator.userAgent.includes('jsdom')) {
      // jsdom loads no pictures, so nothing there tells that this one is missing.
      fireEvent.error(canvas.getByRole('img', { name: 'Medkit' }));
    }
    await waitFor(() => expect(canvas.queryByRole('img', { name: 'Medkit' })).toBeNull());
  },
};

export const LongTexts: Story = {
  parameters: at({
    name: 'Portable reconstruction field emitter with an auxiliary stabiliser',
    description: 'A heavy case with a cracked lid and a warning label in four languages. '.repeat(
      8,
    ),
    effect: `Serial${'0123456789'.repeat(12)}`,
  }),
  play: async (context) => {
    await read(context);
    const effect = await within(context.canvasElement).findByText(/^Serial/);
    await expect(effect.scrollWidth).toBeLessThanOrEqual(effect.clientWidth);
  },
};

export const NotAnItem: Story = {
  parameters: at(),
  play: async (context) => {
    await read(context, sampleQrCode);
    await expectText(context, 'errors.notAnItem');
  },
};

export const UnknownCode: Story = {
  parameters: at(),
  play: async (context) => {
    await read(context, '11112222333344445555666677778888');
    await expectText(context, 'errors.codeNotRecognized');
  },
};

export const CouldNotLoad: Story = {
  parameters: at({}, { interruptions: { GET: failure(500, 'errors.requestFailed') } }),
  play: (context) => expectText(context, 'common.retry'),
};
