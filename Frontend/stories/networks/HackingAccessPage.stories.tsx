import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, fireEvent, userEvent, waitFor, within } from 'storybook/test';
import { HackingAccessPage } from '../../src/breaches/HackingAccessPage';
import type { MessageKey } from '../../src/i18n/messages';
import {
  hackingAccessPath,
  networkSelectionPath,
  networkSignInPath,
} from '../../src/networks/deviceNetworks';
import type {
  FakeBreachesScenario,
  FakeHackingChallengesScenario,
  FakeNetwork,
} from '../fakeApi/FakeApiScenario';
import { fakeHitKey } from '../fakeApi/fakeHackingChallenges';
import type { FakeBreachNode } from '../fakeApi/fakeBreaches';
import { BreachTestPlace } from '../support/BreachTestPlace';
import { expectText, press } from '../support/identifyCardStory';
import { playerStory, storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Hacking access',
  component: HackingAccessPage,
} satisfies Meta<typeof HackingAccessPage>;

export default meta;
type Story = StoryObj<typeof meta>;

const enemyNet: FakeNetwork = { code: 'enemy', name: 'Enemy Net' };
const datapadName = "Captain's log";
const identified = { networkId: enemyNet.code };
const breached = { networkId: enemyNet.code, isBreached: true };
const openInbox: FakeBreachNode = {
  nodeId: 'inbox-kira',
  kind: 'inbox',
  label: 'kira@enemy',
  isOpen: true,
};
const openStorage: FakeBreachNode = {
  nodeId: 'storage-rook',
  kind: 'storage',
  label: 'rook@enemy',
  level: 3,
  isOpen: true,
  folders: [
    { folderId: 'orders', name: 'Orders', level: 2 },
    { folderId: 'vault', name: 'Vault', level: 5 },
    { folderId: 'spare', name: 'Spare parts' },
  ],
  files: [
    {
      fileId: 'manifest',
      title: 'Dock manifest',
      body: '## Pier 9\n\nThe crates leave at **dawn**.\n\n- Medical supplies\n- Spare coils',
      parentFolderId: 'orders',
    },
    { fileId: 'payroll', title: 'Payroll', body: 'Twelve names.', level: 4 },
    { fileId: 'route', title: 'Route home', body: 'Through the *ring*.' },
  ],
};
const lockedStorage: FakeBreachNode = {
  nodeId: 'storage-vex',
  kind: 'storage',
  label: '#3f0c7a52-91de-4b6a-8c55-0d2be17f6a34@enemy',
  level: 5,
};
const nodes: readonly FakeBreachNode[] = [
  openInbox,
  { nodeId: 'storage-kira', kind: 'storage', label: 'kira@enemy', level: 2 },
  { nodeId: 'inbox-rook', kind: 'inbox', label: 'rook@enemy' },
  openStorage,
  lockedStorage,
];

function at(
  breaches: FakeBreachesScenario = {},
  hackingChallenges: FakeHackingChallengesScenario = {},
  search = '',
) {
  return playerStory({
    route: {
      path: `${networkSelectionPath}/:code/hacking-access`,
      url: hackingAccessPath(enemyNet.code),
      search,
    },
    fakeApi: {
      device: [enemyNet],
      breaches: { datapads: { 'PAD-7': datapadName }, ...breaches },
      hackingChallenges: { requiredHits: 3, ...hackingChallenges },
    },
  });
}

function page({ canvasElement }: StoryContext) {
  return within(canvasElement);
}

async function typeInto(context: StoryContext, field: MessageKey, text: string) {
  await userEvent.type(await page(context).findByLabelText(storyText(context, field)), text);
}

async function identify(context: StoryContext) {
  await press(context, 'networkSignIn.typeCode');
  await typeInto(context, 'networkSignIn.accessCode', 'QX7-41P');
  await press(context, 'breach.connect');
}

async function chooseDatapad(context: StoryContext, code: string) {
  await press(context, 'networkSignIn.typeCode');
  await typeInto(context, 'breach.datapadCode', code);
  await press(context, 'breach.chooseDatapad');
}

async function startChallenge(context: StoryContext) {
  await press(context, 'hacking.startChallenge');
  await press(context, 'hacking.startNow');
  return page(context).findByRole('group', { name: storyText(context, 'hacking.terminal') });
}

/** Waits until the page with the nodes has come in. */
async function expectNodes(context: StoryContext) {
  await waitFor(() =>
    expect(
      page(context).getByRole('heading', { name: storyText(context, 'breach.nodes') }),
    ).toBeVisible(),
  );
}

async function expectSignInScreen(context: StoryContext) {
  await expect(
    await page(context).findByText(networkSignInPath(enemyNet.code), { selector: 'code' }),
  ).toBeVisible();
}

function refused(status: number, code: MessageKey): Story {
  return {
    parameters: at({ interruptions: { 'POST /hacking-access': { status, code } } }),
    play: async (context) => {
      await identify(context);
      await expect(await page(context).findByRole('alert')).toHaveTextContent(
        `${storyText(context, 'networkSignIn.refused')}${storyText(context, code)}`,
      );
    },
  };
}

export const Identification: Story = {
  parameters: at(),
  play: async (context) => {
    await expectText(context, 'networkSignIn.scan');
    await expectText(context, 'networkSignIn.typeCode');
    await expectText(context, 'networkSignIn.usePassword');
  },
};

export const Connecting: Story = {
  parameters: at({ accessPending: true }),
  play: async (context) => {
    await identify(context);
    await expect(
      page(context).getByRole('button', { name: storyText(context, 'breach.connect') }),
    ).toBeDisabled();
  },
};

export const NotRecognised = refused(401, 'errors.signInNotRecognised');
export const HackingNotAllowed = refused(403, 'errors.hackingNotAllowed');

export const ProtectedNetwork: Story = {
  parameters: at(),
  play: async (context) => {
    await identify(context);
    await expectText(context, 'breach.protected');
  },
};

export const StartPanel: Story = {
  parameters: at({ session: identified }),
  play: async (context) => {
    await press(context, 'hacking.startChallenge');
    await expectText(context, 'hacking.startNow');
  },
};

export const StartPanelWithLevel: Story = {
  parameters: at({ session: identified, level: 3, showsLevels: true }),
  play: async (context) => {
    await press(context, 'hacking.startChallenge');
    await expectText(context, 'hacking.level');
  },
};

export const Playing: Story = {
  parameters: at({ session: identified }),
  play: async (context) => {
    await expect(await startChallenge(context)).toBeVisible();
  },
};

export const LeavingDuringChallenge: Story = {
  parameters: at({ session: identified }),
  play: async (context) => {
    await startChallenge(context);
    await press(context, 'breach.leave');
    await expectText(context, 'hacking.leaveQuestion');
  },
};

export const Cooldown: Story = {
  parameters: at({ session: identified }, { startsInCooldown: 300 }),
  play: async (context) => {
    await press(context, 'hacking.startChallenge');
    await press(context, 'hacking.startNow');
    await expect(await page(context).findByRole('timer')).toBeVisible();
  },
};

export const ChallengeStillRunning: Story = {
  parameters: at(
    { session: identified },
    { running: { target: 'network', targetId: enemyNet.code } },
  ),
  play: (context) => expectText(context, 'hacking.continue'),
};

export const Won: Story = {
  parameters: at({ session: identified }),
  play: async (context) => {
    const terminal = await startChallenge(context);
    for (let hit = 0; hit < 3; hit += 1) {
      await fireEvent.keyDown(terminal, { key: fakeHitKey });
    }
    await page(context).findByRole(
      'heading',
      { name: storyText(context, 'hacking.complete') },
      { timeout: 5_000 },
    );
    await press(context, 'common.close');
    await expectNodes(context);
  },
};

export const WithoutProtection: Story = {
  parameters: at({ level: 0 }),
  play: async (context) => {
    await identify(context);
    await expectText(context, 'breach.nodes');
  },
};

export const Breached: Story = {
  parameters: at({ session: breached }),
  play: async (context) => {
    await expectText(context, 'breach.news');
    await expectText(context, 'breach.nodes');
    await expectText(context, 'breach.datapadForCopies');
  },
};

export const BreachLoadFailed: Story = {
  parameters: at({
    session: breached,
    interruptions: { 'GET /breach': { status: 500, code: 'errors.requestFailed' } },
  }),
  play: (context) => expectText(context, 'errors.requestFailed'),
};

async function pressNode(context: StoryContext, label: string, kind: MessageKey) {
  const name = new RegExp(`^${label}\\s*${storyText(context, kind)}`);
  await userEvent.click(await page(context).findByRole('button', { name }));
}

export const Nodes: Story = {
  parameters: at({ session: breached, nodes }),
  play: async (context) => {
    await expect(await page(context).findAllByRole('listitem')).toHaveLength(nodes.length);
  },
};

/** The page scrolls, and not the list: it shares the page with other panels. */
export const NodesInFullHeight: Story = {
  parameters: at({ session: breached, nodes }),
  play: async (context) => {
    const list = await page(context).findByRole('list');
    await expect(list.scrollHeight).toBe(list.clientHeight);
  },
};

export const NodesWithLevels: Story = {
  parameters: at({ session: breached, nodes, showsLevels: true }),
  play: async (context) => {
    const mark = storyText(context, 'encryption.lockLevel').replace('{0}', '5');
    await expect(await page(context).findByText(mark)).toBeVisible();
  },
};

export const NodesOnPages: Story = {
  parameters: at({
    session: breached,
    nodes: Array.from({ length: 45 }, (_, index) => ({
      nodeId: `inbox-${index}`,
      kind: 'inbox',
      label: `crew${String(index + 1).padStart(2, '0')}@enemy`,
      level: index % 4,
    })),
  }),
  play: async (context) => {
    await userEvent.click(
      await page(context).findByRole('link', { name: storyText(context, 'mailbox.nextPage') }),
    );
    await expect(await page(context).findByText('crew21@enemy')).toBeVisible();
  },
};

export const NoNodeFound: Story = {
  parameters: at({ session: breached, nodes }),
  play: async (context) => {
    await typeInto(context, 'breach.searchNodes', 'nobody');
    await expectText(context, 'common.noResults');
  },
};

export const NodeInCooldown: Story = {
  parameters: at({
    session: breached,
    nodes: [openInbox, { ...lockedStorage, cooldownSeconds: 300 }],
  }),
  play: async (context) => {
    await expect(await page(context).findByRole('timer')).toBeVisible();
  },
};

export const NodeStartPanel: Story = {
  parameters: at({ session: breached, nodes }),
  play: async (context) => {
    await pressNode(context, 'kira@enemy', 'breach.storage');
    await expectText(context, 'hacking.startNow');
  },
};

export const NodeRefused: Story = {
  parameters: at({
    session: breached,
    nodes,
    interruptions: {
      'POST /breach/nodes/inbox-rook/open': { status: 403, code: 'errors.nodeProtected' },
    },
  }),
  play: async (context) => {
    await pressNode(context, 'rook@enemy', 'breach.inbox');
    await expectText(context, 'errors.nodeProtected');
  },
};

export const OpenInbox: Story = {
  parameters: at({ session: breached, nodes }, {}, `?node=${openInbox.nodeId}`),
  play: async (context) => {
    await expectText(context, 'mailbox.sent');
    await expectText(context, 'breach.nothingToShow');
  },
};

export const OpenStorage: Story = {
  parameters: at({ session: breached, nodes }, {}, `?node=${openStorage.nodeId}`),
  play: async (context) => {
    await expectText(context, 'breach.emptyFolder');
    await press(context, 'breach.backToNodes');
    await expectNodes(context);
  },
};

export const OpenStorageWithLevels: Story = {
  parameters: at(
    { session: breached, nodes, showsLevels: true },
    {},
    `?node=${openStorage.nodeId}`,
  ),
  play: async (context) => {
    const mark = storyText(context, 'encryption.lockLevel').replace('{0}', '5');
    await expect(await page(context).findByText(mark)).toBeVisible();
  },
};

export const LockedFolderChallenge: Story = {
  parameters: at({ session: breached, nodes }, {}, `?node=${openStorage.nodeId}`),
  play: async (context) => {
    const name = storyText(context, 'computer.hackItem').replace('{0}', 'Vault');
    await userEvent.click(await page(context).findByRole('button', { name }));
    await expectText(context, 'hacking.startNow');
  },
};

export const OpenFile: Story = {
  parameters: at(
    { session: breached, nodes, datapadName },
    {},
    `?node=${openStorage.nodeId}&file=manifest`,
  ),
  play: async (context) => {
    const heading = await page(context).findByRole('heading', { name: 'Pier 9' });
    // The real text is hidden until the hacked file has decoded.
    await waitFor(() => expect(heading).toBeVisible(), { timeout: 5_000 });
  },
};

export const FileWithoutADatapad: Story = {
  parameters: at({ session: breached, nodes }, {}, `?node=${openStorage.nodeId}&file=route`),
  play: (context) => expectText(context, 'breach.chooseDatapadFirst'),
};

export const FileCopied: Story = {
  parameters: at(
    { session: breached, nodes, datapadName },
    {},
    `?node=${openStorage.nodeId}&file=route`,
  ),
  play: async (context) => {
    await press(context, 'breach.copyToDatapad');
    const text = storyText(context, 'breach.copied').replace('{0}', () => datapadName);
    await expect(await page(context).findByText(text)).toBeVisible();
  },
};

export const CopyRefused: Story = {
  parameters: at(
    {
      session: breached,
      nodes,
      datapadName,
      interruptions: { 'POST /breach/copies': { status: 409, code: 'errors.datapadFull' } },
    },
    {},
    `?node=${openStorage.nodeId}&file=route`,
  ),
  play: async (context) => {
    await press(context, 'breach.copyToDatapad');
    await expectText(context, 'errors.datapadFull');
  },
};

export const FileGone: Story = {
  parameters: at({ session: breached, nodes }, {}, `?node=${openStorage.nodeId}&file=burnt`),
  play: (context) => expectText(context, 'errors.breachFileGone'),
};

export const FileLocked: Story = {
  parameters: at({ session: breached, nodes }, {}, `?node=${openStorage.nodeId}&file=payroll`),
  play: (context) => expectText(context, 'errors.breachFileLocked'),
};

export const NodeNotOpen: Story = {
  parameters: at({ session: breached, nodes }, {}, `?node=${lockedStorage.nodeId}`),
  play: (context) => expectText(context, 'errors.nodeNotOpen'),
};

export const DatapadChosen: Story = {
  parameters: at({ session: breached }),
  play: async (context) => {
    await chooseDatapad(context, 'PAD-7');
    await expect(await page(context).findByText(datapadName)).toBeVisible();
  },
};

export const DatapadRefused: Story = {
  parameters: at({
    session: breached,
    datapads: { 'PAD-9': 'errors.datapadEncrypted' },
  }),
  play: async (context) => {
    await chooseDatapad(context, 'PAD-9');
    await expectText(context, 'errors.datapadEncrypted');
  },
};

/** What later features bring is not there yet, so a made-up place stands in for a form. */
export const LeavingUnsavedText: Story = {
  args: { places: (place) => <BreachTestPlace {...place} /> },
  parameters: at({ session: breached }),
  play: async (context) => {
    await userEvent.type(await page(context).findByLabelText('Note'), 'Draft');
    await press(context, 'breach.leave');
    await expectText(context, 'unsaved.question');
  },
};

export const Left: Story = {
  parameters: at({ session: breached }),
  play: async (context) => {
    await expectText(context, 'breach.nodes');
    await press(context, 'breach.leave');
    await expectSignInScreen(context);
  },
};

export const ConnectionClosed: Story = {
  parameters: at({
    session: breached,
    interruptions: { 'POST /breach/datapad': { status: 401, code: 'errors.breachEnded' } },
  }),
  play: async (context) => {
    await chooseDatapad(context, 'PAD-7');
    await expectText(context, 'errors.breachEnded');
  },
};
