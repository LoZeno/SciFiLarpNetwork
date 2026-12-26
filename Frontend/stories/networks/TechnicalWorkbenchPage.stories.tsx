import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect, within } from 'storybook/test';
import { TechnicalWorkbenchPage } from '../../src/workbenches/TechnicalWorkbenchPage';
import type { FakeWorkbenchScenario } from '../fakeApi/FakeApiScenario';
import { sampleItem } from '../fakeApi/fakeItems';
import {
  copperWire1,
  powerCell,
  sampleComponents,
  technicalWorkbenchFeature,
} from '../fakeApi/fakeWorkbench';
import { expectText, identifyCardStory } from '../support/identifyCardStory';
import { expectMade, expectOutcome, lay, make } from '../support/workbenchStory';

/** The states that every workbench shares are in the stories of the biochemistry lab. */
const meta = {
  title: 'Player/Technical workbench',
  component: TechnicalWorkbenchPage,
} satisfies Meta<typeof TechnicalWorkbenchPage>;

export default meta;
type Story = StoryObj<typeof meta>;

const mix = [copperWire1, powerCell];

function at(scenario: FakeWorkbenchScenario = {}) {
  return identifyCardStory('technical-workbench', [technicalWorkbenchFeature], {
    technicalWorkbench: { waitSeconds: 0, ...scenario },
  });
}

export const Empty: Story = {
  parameters: at(),
  play: (context) => expectText(context, 'workbenches.benchEmpty'),
};

export const CardsOnTheBench: Story = {
  parameters: at(),
  play: async (context) => {
    await lay(context, sampleComponents);
    await expect(await within(context.canvasElement).findByText('× 2')).toBeVisible();
  },
};

export const Made: Story = {
  parameters: at(),
  play: async (context) => {
    await make(context, mix);
    await expectMade(context);
  },
};

export const MadeWithTheNameOnly: Story = {
  parameters: at({
    product: sampleItem({
      description: undefined,
      effect: undefined,
      charges: undefined,
      expiresOn: undefined,
      imageId: undefined,
    }),
  }),
  play: async (context) => {
    await make(context, mix);
    await expectMade(context);
  },
};

export const BeyondSkill: Story = {
  parameters: at({ comesTo: 'beyondSkill' }),
  play: async (context) => {
    await make(context, mix);
    await expectOutcome(context, 'workbenches.beyondSkill');
  },
};
