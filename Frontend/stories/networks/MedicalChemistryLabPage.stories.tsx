import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect, within } from 'storybook/test';
import { MedicalChemistryLabPage } from '../../src/workbenches/MedicalChemistryLabPage';
import { failure, type FakeWorkbenchScenario } from '../fakeApi/FakeApiScenario';
import {
  blackSalt,
  medicalChemistryLabFeature,
  nightRoot1,
  nightRoot2,
} from '../fakeApi/fakeWorkbench';
import { expectText, identifyCardStory } from '../support/identifyCardStory';
import { expectMade, expectOutcome, lay, make } from '../support/workbenchStory';

/** The states that every workbench shares are in the stories of the biochemistry lab. */
const meta = {
  title: 'Player/Medical chemistry lab',
  component: MedicalChemistryLabPage,
} satisfies Meta<typeof MedicalChemistryLabPage>;

export default meta;
type Story = StoryObj<typeof meta>;

function at(scenario: FakeWorkbenchScenario = {}) {
  return identifyCardStory('medical-chemistry-lab', [medicalChemistryLabFeature], {
    medicalChemistryLab: { waitSeconds: 0, ...scenario },
  });
}

export const Empty: Story = {
  parameters: at(),
  play: (context) => expectText(context, 'workbenches.benchEmpty'),
};

export const CardsOnTheBench: Story = {
  parameters: at(),
  play: async (context) => {
    await lay(context, [nightRoot1, nightRoot2, blackSalt]);
    await expect(await within(context.canvasElement).findByText('× 2')).toBeVisible();
  },
};

export const Running: Story = {
  parameters: at({ waitSeconds: 600 }),
  play: async (context) => {
    await make(context);
    await expectText(context, 'workbenches.running');
  },
};

export const Made: Story = {
  parameters: at(),
  play: async (context) => {
    await make(context);
    await expectMade(context);
  },
};

export const NothingMadeUsedUp: Story = {
  parameters: at({ comesTo: 'nothing', failureUsesUpCards: true }),
  play: async (context) => {
    await make(context);
    await expectOutcome(context, 'workbenches.nothingMadeUsedUp');
  },
};

export const CouldNotLoad: Story = {
  parameters: at({ interruptions: { GET: failure(500, 'errors.requestFailed') } }),
  play: (context) => expectText(context, 'common.retry'),
};
