import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, within } from 'storybook/test';
import { ComputerPage } from '../../src/computer/ComputerPage';
import { failure, type FakeEncryptionScenario } from '../fakeApi/FakeApiScenario';
import { computerFeature, sampleRequestCode } from '../fakeApi/fakeEncryption';
import { forgetFinishedAnimations } from '../support/forgetFinishedAnimations';
import { expectText, identifyCardStory, press } from '../support/identifyCardStory';
import { playEncryptionMinigame } from '../support/playEncryptionMinigame';
import { storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Computer',
  component: ComputerPage,
} satisfies Meta<typeof ComputerPage>;

export default meta;
type Story = StoryObj<typeof meta>;

function at(scenario: FakeEncryptionScenario = {}) {
  return identifyCardStory('computer', [computerFeature], {
    encryption: {
      waiting: [{ itemKind: 'folder', ownerInboxName: 'vex' }],
      level: 2,
      ...scenario,
    },
  });
}

async function openRequest(context: StoryContext, code = sampleRequestCode) {
  await press(context, 'computer.typeCode');
  await userEvent.type(
    await within(context.canvasElement).findByLabelText(
      storyText(context, 'encryption.requestCode'),
    ),
    code,
  );
  await press(context, 'computer.openRequest');
}

async function approve(context: StoryContext) {
  await openRequest(context);
  await press(context, 'computer.start');
  await playEncryptionMinigame(context);
}

export const Ready: Story = {
  parameters: at(),
  play: (context) => expectText(context, 'computer.scan'),
};

export const ScannerOpen: Story = {
  parameters: at(),
  play: async (context) => {
    await press(context, 'computer.scan');
    await expectText(context, 'scanner.heading');
  },
};

export const RequestOpened: Story = {
  parameters: at(),
  play: async (context) => {
    await openRequest(context);
    await expect(await within(context.canvasElement).findByText('vex')).toBeVisible();
  },
};

/** Closing a panel gives the page behind it back to the player, also after a while (SPEC-62). */
export const NextCodeAfterClosing: Story = {
  parameters: at(),
  play: async (context) => {
    await openRequest(context);
    await within(context.canvasElement).findByRole('dialog');
    await forgetFinishedAnimations();
    await press(context, 'common.close');
    await press(context, 'computer.typeCode');
    await expect(
      await within(context.canvasElement).findByLabelText(
        storyText(context, 'encryption.requestCode'),
      ),
    ).toHaveFocus();
  },
};

export const OwnerWithoutInbox: Story = {
  parameters: at({ waiting: [{ itemKind: 'message' }] }),
  play: async (context) => {
    await openRequest(context);
    await expectText(context, 'encryption.message');
  },
};

export const Minigame: Story = {
  parameters: at({ level: 5 }),
  play: async (context) => {
    await openRequest(context);
    await press(context, 'computer.start');
    await press(context, 'hacking.showKeypad');
    await expectText(context, 'encryption.minigameHelp');
  },
};

export const Encrypted: Story = {
  parameters: at(),
  play: async (context) => {
    await approve(context);
    const complete = await within(context.canvasElement).findByText(
      storyText(context, 'encryption.complete'),
    );
    await expect(complete.getBoundingClientRect().bottom).toBeLessThanOrEqual(window.innerHeight);
  },
};

export const ApprovalNotAnswered: Story = {
  parameters: at({
    interruptions: { 'POST /computer/encryption-requests/:id/approval': 'requestLost' },
  }),
  play: async (context) => {
    await approve(context);
    await expectText(context, 'encryption.noAnswer');
  },
};

export const ExpiredDuringMinigame: Story = {
  parameters: at({
    interruptions: {
      'POST /computer/encryption-requests/:id/approval': failure(
        410,
        'errors.encryptionRequestExpired',
      ),
    },
  }),
  play: async (context) => {
    await approve(context);
    await expectText(context, 'errors.encryptionRequestExpired');
  },
};

export const NotRecognized: Story = {
  parameters: at(),
  play: async (context) => {
    await openRequest(context, 'ZZZZZZ');
    await expectText(context, 'errors.encryptionRequestNotFound');
  },
};

export const CouldNotLoad: Story = {
  parameters: at({ interruptions: { 'GET /computer': failure(500, 'errors.requestFailed') } }),
  play: (context) => expectText(context, 'common.retry'),
};
