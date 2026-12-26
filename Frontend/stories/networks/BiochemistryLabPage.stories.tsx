import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, within } from 'storybook/test';
import { BiochemistryLabPage } from '../../src/workbenches/BiochemistryLabPage';
import { failure, type FakeWorkbenchScenario } from '../fakeApi/FakeApiScenario';
import { sampleToxin } from '../fakeApi/fakeSubstances';
import {
  biochemistryLabFeature,
  blackSalt,
  nightRoot1,
  nightRoot2,
  samplePickupCode,
  usedUpCard,
  type FakeInputCard,
} from '../fakeApi/fakeWorkbench';
import { expectText, identifyCardStory, press } from '../support/identifyCardStory';
import { storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Biochemistry lab',
  component: BiochemistryLabPage,
} satisfies Meta<typeof BiochemistryLabPage>;

export default meta;
type Story = StoryObj<typeof meta>;

/** Without a wait time, unless the story sets one. */
function at(scenario: FakeWorkbenchScenario = {}) {
  return identifyCardStory('biochemistry-lab', [biochemistryLabFeature], {
    biochemistryLab: { waitSeconds: 0, ...scenario },
  });
}

async function enter(context: StoryContext, { code }: FakeInputCard) {
  await press(context, 'workbenches.typeCode');
  await userEvent.type(
    await within(context.canvasElement).findByLabelText(
      storyText(context, 'cardIdentification.code'),
    ),
    code,
  );
  await press(context, 'workbenches.addCard');
}

async function lay(context: StoryContext, cards: readonly FakeInputCard[]) {
  for (const card of cards) {
    await enter(context, card);
    await within(context.canvasElement).findAllByText(card.name);
    await within(context.canvasElement).findByRole('button', {
      name: storyText(context, 'workbenches.typeCode'),
    });
  }
}

async function make(context: StoryContext) {
  await lay(context, [nightRoot1, blackSalt]);
  await press(context, 'workbenches.make');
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

export const FailureUsesUpTheCards: Story = {
  parameters: at({ failureUsesUpCards: true }),
  play: async (context) => {
    await lay(context, [nightRoot1]);
    await expectText(context, 'workbenches.failureUsesUpCards');
  },
};

export const BenchFull: Story = {
  parameters: at({ maximumCards: 1 }),
  play: async (context) => {
    await enter(context, nightRoot1);
    await expectText(context, 'workbenches.benchFull');
  },
};

export const CardRefused: Story = {
  parameters: at(),
  play: async (context) => {
    await enter(context, usedUpCard);
    await expectText(context, 'errors.cardUsedUp');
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
    await expect(
      await within(context.canvasElement).findByText(samplePickupCode, undefined, {
        timeout: 5000,
      }),
    ).toBeVisible();
  },
};

export const MadeWithLongTexts: Story = {
  parameters: at({
    product: {
      ...sampleToxin(),
      name: 'Progressive crystalline neurotoxin of the outer colonies',
      description: `${'A grey powder that glows in the dark. '.repeat(10)}Batch${'0123456789'.repeat(12)}`,
    },
  }),
  play: async (context) => {
    await make(context);
    const description = await within(context.canvasElement).findByText(/Batch/, undefined, {
      timeout: 5000,
    });
    await expect(description.scrollWidth).toBeLessThanOrEqual(description.clientWidth);
  },
};

async function expectOutcome(context: StoryContext, key: Parameters<typeof storyText>[1]) {
  await expect(
    await within(context.canvasElement).findByText(storyText(context, key), undefined, {
      timeout: 5000,
    }),
  ).toBeVisible();
}

export const BeyondSkill: Story = {
  parameters: at({ comesTo: 'beyondSkill' }),
  play: async (context) => {
    await make(context);
    await expectOutcome(context, 'workbenches.beyondSkill');
  },
};

export const NothingMade: Story = {
  parameters: at({ comesTo: 'nothing' }),
  play: async (context) => {
    await make(context);
    await expectOutcome(context, 'workbenches.nothingMade');
  },
};

export const NothingMadeUsedUp: Story = {
  parameters: at({ comesTo: 'nothing', failureUsesUpCards: true }),
  play: async (context) => {
    await make(context);
    await expectOutcome(context, 'workbenches.nothingMadeUsedUp');
  },
};

/** Another character used up one of the cards after it was scanned. */
export const CardUsedUpElsewhere: Story = {
  parameters: at({
    interruptions: {
      'POST /attempts': {
        status: 409,
        code: 'errors.benchCardUsedUp',
        errors: { cardIds: [blackSalt.cardId] },
      },
    },
  }),
  play: async (context) => {
    await make(context);
    await expectText(context, 'workbenches.cardUsedUp');
  },
};

export const Stopped: Story = {
  parameters: at({
    interruptions: {
      'POST /attempts/:id/result': failure(410, 'errors.workbenchAttemptStopped'),
    },
  }),
  play: async (context) => {
    await make(context);
    await expectOutcome(context, 'errors.workbenchAttemptStopped');
  },
};

export const ResultNotReceived: Story = {
  parameters: at({ interruptions: { 'POST /attempts/:id/result': 'requestLost' } }),
  play: async (context) => {
    await make(context);
    await expectOutcome(context, 'common.retry');
  },
};

/** A game master turned the switch on while the bench was open. */
export const FailureUsesUpTheCardsFromNowOn: Story = {
  parameters: at({
    interruptions: { 'POST /attempts': failure(409, 'errors.failureNowUsesUpCards') },
  }),
  play: async (context) => {
    await make(context);
    await expectText(context, 'errors.failureNowUsesUpCards');
    await expectText(context, 'workbenches.failureUsesUpCards');
  },
};

export const TooManyAttempts: Story = {
  parameters: at({
    interruptions: { 'POST /attempts': failure(429, 'errors.tooManyWorkbenchAttempts') },
  }),
  play: async (context) => {
    await make(context);
    await expectText(context, 'errors.tooManyWorkbenchAttempts');
  },
};

export const CouldNotLoad: Story = {
  parameters: at({ interruptions: { GET: failure(500, 'errors.requestFailed') } }),
  play: (context) => expectText(context, 'common.retry'),
};
