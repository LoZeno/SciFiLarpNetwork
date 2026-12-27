import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect, fireEvent, waitFor, within } from 'storybook/test';
import { IdentifyItemPage } from '../../src/items/IdentifyItemPage';
import { failure, type FakeItemsScenario } from '../fakeApi/FakeApiScenario';
import { sampleQrCode } from '../fakeApi/fakeDatapads';
import {
  itemIdentificationFeature,
  itemPrintedCode,
  sampleItem,
  type FakeItem,
} from '../fakeApi/fakeItems';
import {
  expectAfterWait,
  expectText,
  identifyCardStory,
  press,
  typeCode,
} from '../support/identifyCardStory';

const meta = {
  title: 'Player/Identify item',
  component: IdentifyItemPage,
} satisfies Meta<typeof IdentifyItemPage>;

export default meta;
type Story = StoryObj<typeof meta>;

function at(item: Partial<FakeItem> = {}, scenario: FakeItemsScenario = {}) {
  return identifyCardStory('identify-item', [itemIdentificationFeature], {
    items: { stored: [sampleItem(item)], ...scenario },
  });
}

export const Ready: Story = {
  parameters: at(),
  play: (context) => expectText(context, 'itemIdentification.scan'),
};

export const ScannerOpen: Story = {
  parameters: at(),
  play: async (context) => {
    await press(context, 'itemIdentification.scan');
    await expectText(context, 'scanner.heading');
  },
};

export const TypingACode: Story = {
  parameters: at(),
  play: async (context) => {
    await press(context, 'cardIdentification.typeCode');
    await expectText(context, 'cardIdentification.identify');
  },
};

export const Identified: Story = {
  parameters: at(),
  play: async (context) => {
    await typeCode(context, itemPrintedCode);
    await expect(
      await within(context.canvasElement).findByRole('img', { name: 'Medkit' }),
    ).toBeVisible();
  },
};

export const UsedUp: Story = {
  parameters: at({ isCardActive: false }),
  play: async (context) => {
    await typeCode(context, itemPrintedCode);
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
    await typeCode(context, itemPrintedCode);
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
    await typeCode(context, itemPrintedCode);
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
    await typeCode(context, itemPrintedCode);
    const effect = await within(context.canvasElement).findByText(/^Serial/);
    await expect(effect.scrollWidth).toBeLessThanOrEqual(effect.clientWidth);
  },
};

export const NotAnItem: Story = {
  parameters: at(),
  play: async (context) => {
    await typeCode(context, sampleQrCode);
    await expectText(context, 'errors.notAnItem');
  },
};

export const UnknownCode: Story = {
  parameters: at(),
  play: async (context) => {
    await typeCode(context, '11112222333344445555666677778888');
    await expectText(context, 'errors.codeNotRecognized');
  },
};

export const CouldNotLoad: Story = {
  parameters: at({}, { interruptions: { GET: failure(500, 'errors.requestFailed') } }),
  play: (context) => expectText(context, 'common.retry'),
};

export const Running: Story = {
  parameters: at({}, { waitSeconds: 600 }),
  play: async (context) => {
    await typeCode(context, itemPrintedCode);
    await expectText(context, 'cardIdentification.running');
  },
};

export const TooManyStarts: Story = {
  parameters: at(
    {},
    {
      interruptions: {
        'POST /identifications': failure(429, 'errors.tooManyIdentifications'),
      },
    },
  ),
  play: async (context) => {
    await typeCode(context, itemPrintedCode);
    await expectText(context, 'errors.tooManyIdentifications');
  },
};

/** Another device started an identification for the same character. */
export const Stopped: Story = {
  parameters: at(
    {},
    {
      waitSeconds: 1,
      interruptions: {
        'GET /identifications/:id': failure(410, 'errors.identificationStopped'),
      },
    },
  ),
  play: async (context) => {
    await typeCode(context, itemPrintedCode);
    await expectAfterWait(context, 'errors.identificationStopped');
  },
};

export const ResultNotReceived: Story = {
  parameters: at(
    {},
    { waitSeconds: 1, interruptions: { 'GET /identifications/:id': 'requestLost' } },
  ),
  play: async (context) => {
    await typeCode(context, itemPrintedCode);
    await expectAfterWait(context, 'common.retry');
  },
};
