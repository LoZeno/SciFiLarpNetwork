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
      encryptionSecondsPerLevel: 1,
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
  parameters: at({ level: 4, encryptionSecondsPerLevel: 30 }),
  play: async (context) => {
    await openRequest(context);
    await expect(await within(context.canvasElement).findByText('vex')).toBeVisible();
  },
};

export const LowerLevelChosen: Story = {
  parameters: at({ level: 4, encryptionSecondsPerLevel: 30 }),
  play: async (context) => {
    await openRequest(context);
    const level = await within(context.canvasElement).findByRole('combobox');
    await userEvent.selectOptions(level, '2');
    await expect(level).toHaveValue('2');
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
  parameters: at({ level: 5, encryptionSecondsPerLevel: 30 }),
  play: async (context) => {
    await openRequest(context);
    await press(context, 'computer.start');
    await press(context, 'hacking.showKeypad');
    await expectText(context, 'encryption.minigameHelp');
  },
};

async function typeSomeKeys(context: StoryContext) {
  await openRequest(context);
  await press(context, 'computer.start');
  const terminal = await within(context.canvasElement).findByRole('group', {
    name: storyText(context, 'hacking.terminal'),
  });
  await expect(terminal).toHaveFocus();
  await userEvent.keyboard('access');
}

function progressBar(context: StoryContext) {
  return within(context.canvasElement).findByRole<HTMLProgressElement>('progressbar', {
    name: storyText(context, 'encryption.progressLabel'),
  });
}

/** Keys faster than the cap move the code on, but not the bar (SPEC-73). */
export const TypingFasterThanTheCap: Story = {
  parameters: at({ encryptionSecondsPerLevel: 30 }),
  play: async (context) => {
    await typeSomeKeys(context);
    await expect((await progressBar(context)).value).toBeLessThan('access'.length);
  },
};

/** A game that was closed goes on from the same key (SPEC-73). */
export const GoingOnWithAGame: Story = {
  parameters: at({ encryptionSecondsPerLevel: 30 }),
  play: async (context) => {
    await typeSomeKeys(context);
    await forgetFinishedAnimations();
    await press(context, 'common.close');
    await openRequest(context);
    await press(context, 'computer.start');
    await expect((await progressBar(context)).value).toBeGreaterThan(0);
  },
};

/** The time of a folder grows with the files in it (SPEC-73). */
export const TimesOfAFolder: Story = {
  parameters: at({ level: 4, encryptionSecondsPerLevel: 30, filesToEncrypt: 5 }),
  play: async (context) => {
    await openRequest(context);
    await expect(await within(context.canvasElement).findByRole('combobox')).toHaveValue('4');
  },
};

export const MoveIntoAnEncryptedFolder: Story = {
  parameters: at({
    level: 4,
    encryptionSecondsPerLevel: 30,
    waiting: [
      {
        itemKind: 'file',
        ownerInboxName: 'vex',
        move: { parentFolderId: 'folder-notes', level: 3 },
      },
    ],
  }),
  play: async (context) => {
    await openRequest(context);
    await expect(await within(context.canvasElement).findByRole('combobox')).toHaveValue('3');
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

export const LevelNoLongerAllowed: Story = {
  parameters: at({
    interruptions: {
      'POST /computer/encryption-requests/:id/approval': failure(
        403,
        'errors.encryptionLevelNotAllowed',
      ),
    },
  }),
  play: async (context) => {
    await approve(context);
    await expectText(context, 'errors.encryptionLevelNotAllowed');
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
