import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, within } from 'storybook/test';
import { MyProductsPage } from '../../src/workbenches/MyProductsPage';
import { failure, type FakeProductsScenario } from '../fakeApi/FakeApiScenario';
import {
  characterProductsFeature,
  manyProducts,
  productsInEveryState,
  sampleProduct,
} from '../fakeApi/fakeCharacterProducts';
import { expectText, identifyCardStory } from '../support/identifyCardStory';
import { storyText } from '../support/playerStory';

const meta = {
  title: 'Player/My products',
  component: MyProductsPage,
} satisfies Meta<typeof MyProductsPage>;

export default meta;
type Story = StoryObj<typeof meta>;

function at(products: FakeProductsScenario) {
  return identifyCardStory('my-products', [characterProductsFeature], { products });
}

export const ToCollect: Story = {
  parameters: at({ stored: productsInEveryState }),
  play: async ({ canvasElement }) => {
    await expect(await within(canvasElement).findByText('Sleeping gas')).toBeVisible();
  },
};

export const AllWithTheirStates: Story = {
  parameters: at({ stored: productsInEveryState }),
  play: async (context) => {
    await userEvent.click(
      await within(context.canvasElement).findByLabelText(
        storyText(context, 'workbenches.showAll'),
      ),
    );
    await expectText(context, 'workbenches.stateHandedOver');
  },
};

export const SeveralPages: Story = {
  parameters: at({ stored: manyProducts(45) }),
  play: (context) => expectText(context, 'mailbox.nextPage'),
};

export const LongName: Story = {
  parameters: at({ stored: [sampleProduct({ name: `Batch${'0123456789'.repeat(12)}` })] }),
  play: async ({ canvasElement }) => {
    const name = await within(canvasElement).findByText(/Batch/);
    await expect(name.scrollWidth).toBeLessThanOrEqual(name.clientWidth);
  },
};

export const NothingToCollect: Story = {
  parameters: at({}),
  play: (context) => expectText(context, 'workbenches.noProducts'),
};

export const CouldNotLoad: Story = {
  parameters: at({ interruption: failure(500, 'errors.requestFailed') }),
  play: (context) => expectText(context, 'common.retry'),
};
