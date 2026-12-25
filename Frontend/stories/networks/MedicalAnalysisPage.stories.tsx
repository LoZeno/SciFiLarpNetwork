import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, within } from 'storybook/test';
import { MedicalAnalysisPage } from '../../src/medicalAnalysis/MedicalAnalysisPage';
import { failure, type FakeMedicalAnalysesScenario } from '../fakeApi/FakeApiScenario';
import {
  healthyPatient,
  medicalAnalysisFeature,
  sampleFever,
  sickPatient,
} from '../fakeApi/fakeMedicalAnalyses';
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

/** Enters a scanned code in the field for a scanner that works as a keyboard, since a story has no camera. */
async function scan(context: StoryContext, code: string) {
  await press(context, 'medicalAnalysis.scan');
  await userEvent.type(
    await within(context.canvasElement).findByLabelText(storyText(context, 'scanner.scannerInput')),
    code,
  );
  await press(context, 'scanner.useCode');
}

export const Ready: Story = {
  parameters: at(),
  play: (context) => expectText(context, 'medicalAnalysis.scan'),
};

export const ScannerOpen: Story = {
  parameters: at(),
  play: async (context) => {
    await press(context, 'medicalAnalysis.scan');
    await expectText(context, 'scanner.scannerInput');
  },
};

export const ScannedSeveralConditions: Story = {
  parameters: at(),
  play: async (context) => {
    await scan(context, sickPatient.qrCode);
    await expect(await within(context.canvasElement).findByText('Void cough')).toBeVisible();
  },
};

export const ScannedHealthy: Story = {
  parameters: at(),
  play: async (context) => {
    await scan(context, healthyPatient.qrCode);
    await expectText(context, 'medicalAnalysis.healthy');
  },
};

export const ScannedNoBloodSample: Story = {
  parameters: at(),
  play: async (context) => {
    await scan(context, '11112222333344445555666677778888');
    await expectText(context, 'medicalAnalysis.notBloodSample');
  },
};

export const ScannedSampleCode: Story = {
  parameters: at(),
  play: async (context) => {
    await scan(context, sampleFever.code);
    await expect(await within(context.canvasElement).findByText(sampleFever.name)).toBeVisible();
  },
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
