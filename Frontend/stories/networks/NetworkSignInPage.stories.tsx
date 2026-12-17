import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, within } from 'storybook/test';
import { deviceRegistrationPath } from '../../src/device/deviceApi';
import type { MessageKey } from '../../src/i18n/messages';
import { characterHomePath, type SignInLocationState } from '../../src/networks/characterSession';
import { networkSelectionPath, networkSignInPath } from '../../src/networks/deviceNetworks';
import { NetworkSignInPage } from '../../src/networks/NetworkSignInPage';
import {
  failure,
  pending,
  type FakeApiScenario,
  type FakeNetwork,
} from '../fakeApi/FakeApiScenario';
import { sampleNetworks } from '../fakeApi/fakeApiHandlers';
import { playerStory, storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Network sign-in',
  component: NetworkSignInPage,
} satisfies Meta<typeof NetworkSignInPage>;

export default meta;
type Story = StoryObj<typeof meta>;

const publicNet: FakeNetwork = { code: 'public', name: 'Public Net' };

function at(fakeApi: FakeApiScenario, code = publicNet.code, state?: SignInLocationState) {
  return playerStory({
    route: {
      path: `${networkSelectionPath}/:code/sign-in`,
      url: networkSignInPath(code),
      ...(state === undefined ? {} : { state }),
    },
    fakeApi,
  });
}

async function expectText(context: StoryContext, key: MessageKey) {
  await expect(
    await within(context.canvasElement).findByText(storyText(context, key)),
  ).toBeVisible();
}

async function expectSignInChoices(context: StoryContext) {
  await expectText(context, 'networkSignIn.scan');
  await expectText(context, 'networkSignIn.typeCode');
  await expectText(context, 'networkSignIn.usePassword');
}

async function showCodeEntry(context: StoryContext) {
  await userEvent.click(
    await within(context.canvasElement).findByRole('button', {
      name: storyText(context, 'networkSignIn.typeCode'),
    }),
  );
}

async function expectWentTo(context: StoryContext, path: string) {
  await expect(
    await within(context.canvasElement).findByText(path, { selector: 'code' }),
  ).toBeVisible();
}

async function signIn(context: StoryContext) {
  const canvas = within(context.canvasElement);
  await showCodeEntry(context);
  await userEvent.type(
    await canvas.findByLabelText(storyText(context, 'networkSignIn.accessCode')),
    'QX7-41P',
  );
  await userEvent.click(
    canvas.getByRole('button', { name: storyText(context, 'networkSignIn.signIn') }),
  );
}

async function showPasswordEntry(context: StoryContext) {
  await userEvent.click(
    await within(context.canvasElement).findByRole('button', {
      name: storyText(context, 'networkSignIn.usePassword'),
    }),
  );
}

async function signInWithPassword(context: StoryContext) {
  const canvas = within(context.canvasElement);
  await showPasswordEntry(context);
  await userEvent.type(canvas.getByLabelText(storyText(context, 'networkSignIn.userName')), 'kira');
  await userEvent.type(
    canvas.getByLabelText(storyText(context, 'networkSignIn.password')),
    'stardust-7',
  );
  await userEvent.click(
    canvas.getByRole('button', { name: storyText(context, 'networkSignIn.signIn') }),
  );
}

function refused(code: MessageKey): Story {
  return {
    parameters: at({ device: [publicNet], signIn: failure(401, code) }),
    play: async (context) => {
      await signIn(context);
      await expect(await within(context.canvasElement).findByRole('alert')).toHaveTextContent(
        `${storyText(context, 'networkSignIn.refused')}${storyText(context, code)}`,
      );
    },
  };
}

export const DeviceCheckLoading: Story = {
  parameters: at({ device: [publicNet], openNetwork: pending }),
  play: (context) => expectText(context, 'common.loading'),
};

export const NetworkListFailed: Story = {
  parameters: at({ device: failure(500, 'errors.requestFailed') }),
  play: (context) => expectText(context, 'errors.requestFailed'),
};

export const NetworkNotFound: Story = {
  parameters: at({ device: sampleNetworks }, 'unknown'),
  play: (context) => expectText(context, 'networkSignIn.notFound'),
};

export const NoNetworks: Story = {
  parameters: at({ device: [] }),
  play: (context) => expectText(context, 'networkSelection.noNetworks'),
};

export const OpeningFailed: Story = {
  parameters: at({ device: sampleNetworks, openNetwork: failure(500, 'errors.requestFailed') }),
  play: async (context) => {
    await expect(
      await within(context.canvasElement).findByRole('button', {
        name: storyText(context, 'common.retry'),
      }),
    ).toBeVisible();
  },
};

export const NetworkRefused: Story = {
  parameters: at({
    device: sampleNetworks,
    openNetwork: failure(403, 'errors.deviceNetworkNotAllowed'),
  }),
  play: (context) => expectText(context, 'errors.deviceNetworkNotAllowed'),
};

export const OneNetwork: Story = {
  parameters: at({ device: [publicNet] }),
  play: expectSignInChoices,
};

export const SeveralNetworks: Story = {
  parameters: at({ device: sampleNetworks }),
  play: (context) => expectText(context, 'networkSignIn.otherNetwork'),
};

export const SessionEnded: Story = {
  parameters: at({ device: [publicNet] }, publicNet.code, {
    arrival: 'sessionEnded',
  }),
  play: (context) => expectText(context, 'errors.characterSessionEnded'),
};

export const SignedOut: Story = {
  parameters: at({ device: [publicNet] }, publicNet.code, { arrival: 'signedOut' }),
  play: (context) => expectText(context, 'networkSignIn.signedOut'),
};

export const NotRecognised = refused('errors.signInNotRecognised');
export const NotActive = refused('errors.signInNotActive');
export const NotRegisteredToday = refused('errors.signInNotRegisteredToday');
export const CharacterNotAllowed = refused('errors.signInNetworkNotAllowed');

export const OtherError: Story = {
  parameters: at({ device: [publicNet], signIn: failure(500, 'errors.requestFailed') }),
  play: async (context) => {
    await signIn(context);
    await expect(await within(context.canvasElement).findByRole('alert')).toHaveTextContent(
      storyText(context, 'errors.requestFailed'),
    );
  },
};

export const SigningIn: Story = {
  parameters: at({ device: [publicNet], signIn: pending }),
  play: async (context) => {
    const canvas = within(context.canvasElement);
    await signIn(context);
    await expect(
      canvas.getByLabelText(storyText(context, 'networkSignIn.accessCode')),
    ).toBeDisabled();
    await expect(
      canvas.getByRole('button', { name: storyText(context, 'networkSignIn.signIn') }),
    ).toBeDisabled();
    await expect(
      canvas.getByRole('button', { name: storyText(context, 'networkSignIn.scan') }),
    ).toBeDisabled();
  },
};

export const SignedIn: Story = {
  parameters: at({ device: [publicNet] }),
  play: async (context) => {
    await signIn(context);
    await expectWentTo(context, characterHomePath(publicNet.code));
  },
};

export const DeviceUnregisteredOnSignIn: Story = {
  parameters: at({ device: [publicNet], signIn: failure(403, 'errors.deviceNotRegistered') }),
  play: async (context) => {
    await signIn(context);
    await expectWentTo(context, deviceRegistrationPath);
  },
};

export const UploadedBackground: Story = {
  parameters: at({ device: [{ ...publicNet, backgroundImage: true }] }),
  play: expectSignInChoices,
};

export const CodeEntryOpen: Story = {
  parameters: at({ device: [publicNet] }),
  play: async (context) => {
    await showCodeEntry(context);
    await expect(
      within(context.canvasElement).getByLabelText(storyText(context, 'networkSignIn.accessCode')),
    ).toBeVisible();
  },
};

export const PasswordEntryOpen: Story = {
  parameters: at({ device: [publicNet] }),
  play: async (context) => {
    await showPasswordEntry(context);
    await expect(
      within(context.canvasElement).getByLabelText(storyText(context, 'networkSignIn.password')),
    ).toBeVisible();
  },
};

export const PasswordNotRecognised: Story = {
  parameters: at({
    device: [publicNet],
    signIn: failure(401, 'errors.signInPasswordNotRecognised'),
  }),
  play: async (context) => {
    await signInWithPassword(context);
    await expectText(context, 'errors.signInPasswordNotRecognised');
  },
};

export const SignedInWithPassword: Story = {
  parameters: at({ device: [publicNet] }),
  play: async (context) => {
    await signInWithPassword(context);
    await expectWentTo(context, characterHomePath(publicNet.code));
  },
};

export const ScannerOpen: Story = {
  parameters: at({ device: [publicNet] }),
  play: async (context) => {
    const canvas = within(context.canvasElement);
    await userEvent.click(
      await canvas.findByRole('button', { name: storyText(context, 'networkSignIn.scan') }),
    );
    await expect(
      await canvas.findByRole('heading', { name: storyText(context, 'scanner.heading') }),
    ).toBeVisible();
  },
};
