import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, within } from 'storybook/test';
import { DeviceRegistrationPage } from '../../src/device/DeviceRegistrationPage';
import { deviceRegistrationPath } from '../../src/device/deviceApi';
import type { MessageKey } from '../../src/i18n/messages';
import { failure, pending, type FakeApiScenario } from '../fakeApi/FakeApiScenario';
import { playerStory, storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Device registration',
  component: DeviceRegistrationPage,
} satisfies Meta<typeof DeviceRegistrationPage>;

export default meta;
type Story = StoryObj<typeof meta>;

function at(fakeApi: FakeApiScenario) {
  return playerStory({
    route: { path: deviceRegistrationPath, url: deviceRegistrationPath },
    fakeApi,
  });
}

async function register(context: StoryContext) {
  const canvas = within(context.canvasElement);
  await userEvent.type(
    await canvas.findByLabelText(storyText(context, 'deviceRegistration.code')),
    'K7Q2-M4XP',
  );
  await userEvent.type(
    canvas.getByLabelText(storyText(context, 'deviceRegistration.deviceName')),
    'Lab terminal',
  );
  const registerButton = canvas.getByRole('button', {
    name: storyText(context, 'deviceRegistration.register'),
  });
  await expect(registerButton).toBeEnabled();
  await userEvent.click(registerButton);
}

function refusedCode(status: number, code: MessageKey): Story {
  return {
    parameters: at({ registration: 'new', register: failure(status, code) }),
    play: async (context) => {
      await register(context);
      await expect(await within(context.canvasElement).findByRole('alert')).toHaveTextContent(
        storyText(context, code),
      );
    },
  };
}

export const Loading: Story = {
  parameters: at({ registration: pending }),
  play: async (context) => {
    await expect(
      await within(context.canvasElement).findByText(storyText(context, 'common.loading')),
    ).toBeVisible();
  },
};

export const NewDevice: Story = {
  parameters: at({ registration: 'new' }),
  play: async (context) => {
    await expect(
      await within(context.canvasElement).findByLabelText(
        storyText(context, 'deviceRegistration.code'),
      ),
    ).toBeVisible();
  },
};

export const CodeUnknown = refusedCode(400, 'errors.registrationCodeUnknown');
export const CodeUsed = refusedCode(409, 'errors.registrationCodeUsed');
export const CodeExpired = refusedCode(409, 'errors.registrationCodeExpired');
export const CodeNetworksDisabled = refusedCode(409, 'errors.registrationCodeNetworksUnavailable');
export const DeviceNameTaken = refusedCode(409, 'errors.deviceNameAlreadyUsed');

export const AlreadyRegistered: Story = {
  parameters: at({
    registration: 'new',
    register: failure(409, 'errors.deviceAlreadyRegistered'),
    registeredMeanwhile: 'Lab terminal',
  }),
  play: async (context) => {
    await register(context);
    await expect(
      await within(context.canvasElement).findByText(
        storyText(context, 'deviceRegistration.registeredAs').replace('{0}', 'Lab terminal'),
      ),
    ).toBeVisible();
  },
};

export const RegisteredDevice: Story = {
  parameters: at({ registration: { deviceName: 'Lab terminal' } }),
  play: async (context) => {
    await expect(
      await within(context.canvasElement).findByText(
        storyText(context, 'deviceRegistration.registeredAs').replace('{0}', 'Lab terminal'),
      ),
    ).toBeVisible();
  },
};

export const ServerError: Story = {
  parameters: at({ registration: failure(500, 'errors.requestFailed') }),
  play: async (context) => {
    await expect(await within(context.canvasElement).findByRole('alert')).toHaveTextContent(
      storyText(context, 'errors.requestFailed'),
    );
  },
};

export const Registering: Story = {
  parameters: at({ registration: 'new', register: pending }),
  play: async (context) => {
    await register(context);
    await expect(
      within(context.canvasElement).getByRole('button', {
        name: storyText(context, 'deviceRegistration.register'),
      }),
    ).toBeDisabled();
  },
};

export const Registered: Story = {
  parameters: at({ registration: 'new' }),
  play: async (context) => {
    await register(context);
    await expect(
      await within(context.canvasElement).findByRole('heading', {
        name: storyText(context, 'deviceRegistration.registered'),
      }),
    ).toBeVisible();
  },
};
