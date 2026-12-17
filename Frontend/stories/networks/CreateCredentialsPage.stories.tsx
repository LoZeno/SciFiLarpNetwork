import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, within } from 'storybook/test';
import { deviceRegistrationPath } from '../../src/device/deviceApi';
import type { MessageKey } from '../../src/i18n/messages';
import { characterHomePath } from '../../src/networks/characterSession';
import { CreateCredentialsPage } from '../../src/networks/CreateCredentialsPage';
import { createCredentialsPath, networkSelectionPath } from '../../src/networks/deviceNetworks';
import {
  failure,
  pending,
  type FakeApiScenario,
  type FakeNetwork,
} from '../fakeApi/FakeApiScenario';
import { playerStory, storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Create sign-in credentials',
  component: CreateCredentialsPage,
} satisfies Meta<typeof CreateCredentialsPage>;

export default meta;
type Story = StoryObj<typeof meta>;

const publicNet: FakeNetwork = { code: 'public', name: 'Public Net' };
const password = 'stardust-7';

function at(createCredentials?: FakeApiScenario['createCredentials']) {
  return playerStory({
    route: {
      path: `${networkSelectionPath}/:code/create-credentials`,
      url: createCredentialsPath(publicNet.code),
    },
    fakeApi: {
      device: [publicNet],
      ...(createCredentials === undefined ? {} : { createCredentials }),
    },
  });
}

async function expectText(context: StoryContext, key: MessageKey) {
  await expect(
    await within(context.canvasElement).findByText(storyText(context, key)),
  ).toBeVisible();
}

async function type(context: StoryContext, label: MessageKey, value: string) {
  await userEvent.type(
    await within(context.canvasElement).findByLabelText(storyText(context, label)),
    value,
  );
}

async function create(context: StoryContext, confirmation = password) {
  await type(context, 'networkSignIn.accessCode', 'K7QM-3XRP-W9TD');
  await type(context, 'networkSignIn.userName', 'kira');
  await type(context, 'networkSignIn.password', password);
  await type(context, 'accounts.confirmPassword', confirmation);
  await userEvent.click(
    within(context.canvasElement).getByRole('button', {
      name: storyText(context, 'networkSignIn.createCredentials'),
    }),
  );
}

async function expectWentTo(context: StoryContext, path: string) {
  await expect(await within(context.canvasElement).findByText(path)).toBeVisible();
}

function refused(status: number, code: MessageKey): Story {
  return {
    parameters: at(failure(status, code)),
    play: async (context) => {
      await create(context);
      await expectText(context, code);
    },
  };
}

export const EmptyForm: Story = {
  parameters: at(),
  play: (context) => expectText(context, 'networkSignIn.credentialsReplace'),
};

export const ScannerOpen: Story = {
  parameters: at(),
  play: async (context) => {
    await userEvent.click(
      await within(context.canvasElement).findByRole('button', {
        name: storyText(context, 'networkSignIn.scan'),
      }),
    );
    await expectText(context, 'scanner.heading');
  },
};

export const PasswordsDoNotMatch: Story = {
  parameters: at(),
  play: async (context) => {
    await create(context, 'stardust-8');
    await expectText(context, 'accounts.passwordsDoNotMatch');
  },
};

export const AccessCodeNotRecognised = refused(401, 'errors.signInNotRecognised');
export const InvalidUserName = refused(400, 'errors.invalidSignInUserName');
export const UserNameAlreadyUsed = refused(409, 'errors.signInUserNameAlreadyUsed');
export const InvalidPassword = refused(400, 'errors.invalidSignInPassword');
export const NotSaved = refused(503, 'errors.signInCredentialsNotSaved');

export const Saving: Story = {
  parameters: at(pending),
  play: async (context) => {
    await create(context);
    await expect(
      within(context.canvasElement).getByRole('button', {
        name: storyText(context, 'networkSignIn.createCredentials'),
      }),
    ).toBeDisabled();
  },
};

export const SavedButSignInRefused: Story = {
  parameters: at({ savedOnly: 'errors.signInNotRegisteredToday' }),
  play: async (context) => {
    await create(context);
    await expectText(context, 'networkSignIn.credentialsSaved');
    await expectText(context, 'errors.signInNotRegisteredToday');
  },
};

export const SavedAndSignedIn: Story = {
  parameters: at(),
  play: async (context) => {
    await create(context);
    await expectWentTo(context, characterHomePath(publicNet.code));
  },
};

export const DeviceUnregisteredMeanwhile: Story = {
  parameters: at(failure(403, 'errors.deviceNotRegistered')),
  play: async (context) => {
    await create(context);
    await expectWentTo(context, deviceRegistrationPath);
  },
};
