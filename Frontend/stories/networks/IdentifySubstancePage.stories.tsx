import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect, within } from 'storybook/test';
import { IdentifySubstancePage } from '../../src/substances/IdentifySubstancePage';
import { failure, type FakeSubstancesScenario } from '../fakeApi/FakeApiScenario';
import { sampleQrCode } from '../fakeApi/fakeDatapads';
import {
  sampleSubstance,
  sampleToxin,
  substanceIdentificationFeature,
  substancePrintedCode,
  toxinPrintedCode,
  toxinRoles,
  type FakeSubstance,
} from '../fakeApi/fakeSubstances';
import {
  expectAfterWait,
  expectText,
  identifyCardStory,
  typeCode,
} from '../support/identifyCardStory';

const meta = {
  title: 'Player/Identify substance',
  component: IdentifySubstancePage,
} satisfies Meta<typeof IdentifySubstancePage>;

export default meta;
type Story = StoryObj<typeof meta>;

function at(substance: Partial<FakeSubstance> = {}, scenario: FakeSubstancesScenario = {}) {
  return identifyCardStory('identify-substance', [substanceIdentificationFeature], {
    substances: { stored: [sampleSubstance(substance), sampleToxin()], ...scenario },
  });
}

export const Ready: Story = {
  parameters: at(),
  play: (context) => expectText(context, 'substanceIdentification.scan'),
};

export const Identified: Story = {
  parameters: at(),
  play: async (context) => {
    await typeCode(context, substancePrintedCode);
    await expect(
      await within(context.canvasElement).findByRole('img', { name: 'Antidote' }),
    ).toBeVisible();
  },
};

export const UsedUp: Story = {
  parameters: at({ isCardActive: false }),
  play: async (context) => {
    await typeCode(context, substancePrintedCode);
    await expectText(context, 'substanceIdentification.usedUp');
  },
};

/** For a character with Gives Toxin Identification. */
export const IdentifiedToxin: Story = {
  parameters: at({}, { readableRoles: toxinRoles }),
  play: async (context) => {
    await typeCode(context, toxinPrintedCode);
    await expectText(context, 'substances.role.toxin');
  },
};

/** An ingredient with nothing but what every substance has. */
export const PlainIngredient: Story = {
  parameters: at({
    name: 'Blue moss',
    typeName: 'Herb',
    role: 'ingredient',
    description: undefined,
    effect: undefined,
    useMode: 'inert',
    efficacy: 0,
    expiresOn: undefined,
    imageId: undefined,
  }),
  play: async (context) => {
    await typeCode(context, substancePrintedCode);
    await expectText(context, 'substances.role.ingredient');
  },
};

export const LongTexts: Story = {
  parameters: at({
    name: 'Concentrated reconstruction serum with an auxiliary stabiliser',
    description: 'A heavy vial with a cracked lid and a warning label in four languages. '.repeat(
      8,
    ),
    effect: `Batch${'0123456789'.repeat(12)}`,
  }),
  play: async (context) => {
    await typeCode(context, substancePrintedCode);
    const effect = await within(context.canvasElement).findByText(/^Batch/);
    await expect(effect.scrollWidth).toBeLessThanOrEqual(effect.clientWidth);
  },
};

export const NotIdentifiable: Story = {
  parameters: at(),
  play: async (context) => {
    await typeCode(context, toxinPrintedCode);
    await expectText(context, 'errors.substanceNotIdentifiable');
  },
};

/** A medicine is as closed to a character with only Gives Toxin Identification as a toxin is to the others. */
export const MedicineNotIdentifiable: Story = {
  parameters: at({}, { readableRoles: toxinRoles }),
  play: async (context) => {
    await typeCode(context, substancePrintedCode);
    await expectText(context, 'errors.substanceNotIdentifiable');
  },
};

export const NotASubstance: Story = {
  parameters: at(),
  play: async (context) => {
    await typeCode(context, sampleQrCode);
    await expectText(context, 'errors.notASubstance');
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
    await typeCode(context, substancePrintedCode);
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
    await typeCode(context, substancePrintedCode);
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
    await typeCode(context, substancePrintedCode);
    await expectAfterWait(context, 'errors.identificationStopped');
  },
};

export const ResultNotReceived: Story = {
  parameters: at(
    {},
    { waitSeconds: 1, interruptions: { 'GET /identifications/:id': 'requestLost' } },
  ),
  play: async (context) => {
    await typeCode(context, substancePrintedCode);
    await expectAfterWait(context, 'common.retry');
  },
};
