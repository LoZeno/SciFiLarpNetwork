import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, within } from 'storybook/test';
import { MedicalAnalysisPage } from '../../src/medicalAnalysis/MedicalAnalysisPage';
import { failure, type FakeMedicalAnalysesScenario } from '../fakeApi/FakeApiScenario';
import { medicalAnalysisFeature, sampleFever } from '../fakeApi/fakeMedicalAnalyses';
import { expectText, identifyCardStory, press } from '../support/identifyCardStory';
import { storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Medical analysis',
  component: MedicalAnalysisPage,
} satisfies Meta<typeof MedicalAnalysisPage>;

export default meta;
type Story = StoryObj<typeof meta>;

/** Without a wait time, unless the story sets one. */
function at(scenario: FakeMedicalAnalysesScenario = {}) {
  return identifyCardStory('medical-analysis', [medicalAnalysisFeature], {
    medicalAnalyses: { waitSeconds: 0, ...scenario },
  });
}

async function analyse(context: StoryContext, code: string) {
  await press(context, 'medicalAnalysis.typeCode');
  await userEvent.type(
    await within(context.canvasElement).findByLabelText(
      storyText(context, 'medicalAnalysis.sampleCode'),
    ),
    code,
  );
  await press(context, 'medicalAnalysis.analyse');
}

export const Ready: Story = {
  parameters: at(),
  play: (context) => expectText(context, 'medicalAnalysis.typeCode'),
};

export const Running: Story = {
  parameters: at({ waitSeconds: 600 }),
  play: async (context) => {
    await analyse(context, sampleFever.code);
    await expectText(context, 'medicalAnalysis.running');
  },
};

export const ConditionFound: Story = {
  parameters: at(),
  play: async (context) => {
    await analyse(context, sampleFever.code);
    await expect(await within(context.canvasElement).findByText(sampleFever.name)).toBeVisible();
  },
};

export const LongTexts: Story = {
  parameters: at({
    stored: [
      {
        code: sampleFever.code,
        name: 'Progressive crystalline degeneration of the outer implants',
        description: `${'The implants grow cold and stop answering. '.repeat(10)}Batch${'0123456789'.repeat(12)}`,
      },
    ],
  }),
  play: async (context) => {
    await analyse(context, sampleFever.code);
    const description = await within(context.canvasElement).findByText(/Batch/);
    await expect(description.scrollWidth).toBeLessThanOrEqual(description.clientWidth);
  },
};

export const NotRecognized: Story = {
  parameters: at(),
  play: async (context) => {
    await analyse(context, 'ZZ99');
    await expectText(context, 'medicalAnalysis.notRecognized');
  },
};

/** Another device started an analysis for the same character. */
export const Stopped: Story = {
  parameters: at({
    waitSeconds: 1,
    interruptions: { 'GET /analyses/:id': failure(410, 'errors.analysisStopped') },
  }),
  play: async (context) => {
    await analyse(context, sampleFever.code);
    await within(context.canvasElement).findByText(
      storyText(context, 'errors.analysisStopped'),
      undefined,
      { timeout: 5000 },
    );
  },
};

export const ResultNotReceived: Story = {
  parameters: at({ waitSeconds: 1, interruptions: { 'GET /analyses/:id': 'requestLost' } }),
  play: async (context) => {
    await analyse(context, sampleFever.code);
    await within(context.canvasElement).findByRole(
      'button',
      { name: storyText(context, 'common.retry') },
      { timeout: 5000 },
    );
  },
};

export const InvalidCode: Story = {
  parameters: at(),
  play: async (context) => {
    await analyse(context, 'X4');
    await expectText(context, 'errors.invalidSampleCode');
  },
};

export const TooManyAnalyses: Story = {
  parameters: at({
    interruptions: { 'POST /analyses': failure(429, 'errors.tooManyAnalysisAttempts') },
  }),
  play: async (context) => {
    await analyse(context, sampleFever.code);
    await expectText(context, 'errors.tooManyAnalysisAttempts');
  },
};

export const CouldNotLoad: Story = {
  parameters: at({ interruptions: { GET: failure(500, 'errors.requestFailed') } }),
  play: (context) => expectText(context, 'common.retry'),
};
