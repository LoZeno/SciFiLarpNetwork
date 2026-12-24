import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, within } from 'storybook/test';
import type { MessageKey } from '../../src/i18n/messages';
import { networkSelectionPath } from '../../src/networks/deviceNetworks';
import { IdentifySubstancePage } from '../../src/substances/IdentifySubstancePage';
import { failure, type FakeNetwork, type FakeSubstancesScenario } from '../fakeApi/FakeApiScenario';
import { sampleQrCode } from '../fakeApi/fakeDatapads';
import {
  sampleSubstance,
  sampleToxin,
  substanceIdentificationFeature,
  substanceQrCode,
  toxinQrCode,
  type FakeSubstance,
} from '../fakeApi/fakeSubstances';
import { playerStory, storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Identify substance',
  component: IdentifySubstancePage,
} satisfies Meta<typeof IdentifySubstancePage>;

export default meta;
type Story = StoryObj<typeof meta>;

const publicNet: FakeNetwork = { code: 'public', name: 'Public Net' };

function at(substance: Partial<FakeSubstance> = {}, scenario: FakeSubstancesScenario = {}) {
  return playerStory({
    route: {
      path: `${networkSelectionPath}/:code/identify-substance`,
      isSignedInPage: true,
      url: `${networkSelectionPath}/${publicNet.code}/identify-substance`,
    },
    fakeApi: {
      device: [publicNet],
      session: { title: 'Doctor', name: 'Kira', features: [substanceIdentificationFeature] },
      substances: { stored: [sampleSubstance(substance), sampleToxin()], ...scenario },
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
async function read(context: StoryContext, code = substanceQrCode) {
  await press(context, 'substanceIdentification.scan');
  await userEvent.type(
    await within(context.canvasElement).findByLabelText(storyText(context, 'scanner.scannerInput')),
    code,
  );
  await press(context, 'scanner.useCode');
}

export const Ready: Story = {
  parameters: at(),
  play: (context) => expectText(context, 'substanceIdentification.scan'),
};

export const Identified: Story = {
  parameters: at(),
  play: async (context) => {
    await read(context);
    await expect(
      await within(context.canvasElement).findByRole('img', { name: 'Antidote' }),
    ).toBeVisible();
  },
};

export const UsedUp: Story = {
  parameters: at({ isCardActive: false }),
  play: async (context) => {
    await read(context);
    await expectText(context, 'substanceIdentification.usedUp');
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
    await read(context);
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
    await read(context);
    const effect = await within(context.canvasElement).findByText(/^Batch/);
    await expect(effect.scrollWidth).toBeLessThanOrEqual(effect.clientWidth);
  },
};

export const NotIdentifiable: Story = {
  parameters: at(),
  play: async (context) => {
    await read(context, toxinQrCode);
    await expectText(context, 'errors.substanceNotIdentifiable');
  },
};

export const NotASubstance: Story = {
  parameters: at(),
  play: async (context) => {
    await read(context, sampleQrCode);
    await expectText(context, 'errors.notASubstance');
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
