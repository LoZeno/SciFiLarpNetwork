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
import type { FakeBreachStory, FakePlanting } from '../fakeApi/fakeBreachNews';
import { isAccessWaiting } from '../fakeApi/fakePendingAccess';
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
  messages: [
    {
      placeId: 'supply',
      title: 'Supply run',
      body: '## Pier 9\n\nMeet at the dock at **dawn**.\n\n- Bring the coils\n- Tell nobody',
      addresses: ['rook@enemy'],
      sentAtUtc: '2027-05-01T20:14:00Z',
      attachments: [
        { attachmentId: 'map', title: 'Dock map', body: 'The *north* gate is open.' },
        { attachmentId: 'crew', title: 'Crew list', body: 'Vex, Kael and Mira.' },
      ],
    },
    {
      placeId: 'orders',
      title: 'New orders',
      body: 'Hold the ring.',
      addresses: ['command@enemy'],
      sentAtUtc: '2027-05-01T18:02:00Z',
      level: 4,
    },
    {
      placeId: 'doubts',
      title: 'Doubts',
      body: 'I do not trust them.',
      addresses: ['vex@enemy'],
      sentAtUtc: '2027-04-30T09:41:00Z',
      isHidden: true,
    },
    {
      placeId: 'reply',
      view: 'sent',
      title: 'On my way',
      body: 'I will be there.',
      addresses: ['rook@enemy', 'vex@enemy', 'nobody@enemy'],
      sentAtUtc: '2027-05-01T20:20:00Z',
    },
    {
      placeId: 'plan',
      view: 'sent',
      title: 'The plan',
      body: 'We leave at noon.',
      addresses: ['vex@enemy'],
      sentAtUtc: '2027-04-30T10:05:00Z',
      isHidden: true,
    },
  ],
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

const news: readonly FakeBreachStory[] = [
  {
    storyId: 'fleet',
    title: 'Fleet arrives at dawn',
    body: '## Pier 9\n\nThe **third fleet** docks tomorrow.\n\n- All leave is cancelled\n- Pier 9 is closed',
    displayAuthor: 'Station Command',
    startsAtUtc: '2027-05-01T19:00:00Z',
    level: 4,
  },
  {
    storyId: 'water',
    title: 'Water rationing ends',
    body: 'The tanks are full again.',
    displayAuthor: 'Vex',
    startsAtUtc: '2027-04-30T08:30:00Z',
    level: 2,
    isOpen: true,
  },
  {
    storyId: 'race',
    title: 'Ring race results',
    body: 'Mira wins by a *nose*.',
    startsAtUtc: '2027-04-29T21:15:00Z',
    level: 1,
  },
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
    await waitFor(() => expect(isAccessWaiting()).toBe(true));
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
    await expectText(context, 'newsFeed.empty');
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

/** @param search The story that is open, such as `?story=fleet`. */
function atNews(search = '', breaches: FakeBreachesScenario = {}) {
  return at({ session: breached, nodes, news, ...breaches }, {}, search);
}

async function openEditor(context: StoryContext) {
  await press(context, 'breach.changeStory');
  return page(context).findByLabelText(storyText(context, 'news.title'));
}

async function typeTitleAndSave(context: StoryContext) {
  await userEvent.type(await openEditor(context), '!');
  await press(context, 'common.save');
}

export const News: Story = {
  parameters: atNews(),
  play: async (context) => {
    await expect(await page(context).findByRole('link', { name: /Fleet arrives/ })).toBeVisible();
  },
};

export const NewsLoadFailed: Story = {
  parameters: atNews('', {
    interruptions: { 'GET /breach/news': { status: 500, code: 'errors.requestFailed' } },
  }),
  play: (context) => expectText(context, 'errors.requestFailed'),
};

export const NewsStory: Story = {
  parameters: atNews('?story=fleet'),
  play: async (context) => {
    await expect(
      await page(context).findByRole('button', { name: storyText(context, 'newsFeed.previous') }),
    ).toBeDisabled();
  },
};

export const NewsStoryWithLevel: Story = {
  parameters: atNews('?story=fleet', { showsLevels: true }),
  play: async (context) => {
    const mark = storyText(context, 'encryption.lockLevel').replace('{0}', '4');
    await expect(await page(context).findByText(mark)).toBeVisible();
  },
};

export const FlaggedNewsStory: Story = {
  parameters: atNews('?story=water', {
    news: news.map((story) => ({ ...story, isFlaggedAsFake: story.storyId === 'water' })),
  }),
  play: async (context) => {
    await expect(
      await page(context).findByRole('heading', {
        name: storyText(context, 'newsFeed.flaggedAsFake'),
      }),
    ).toBeVisible();
  },
};

export const LastNewsStory: Story = {
  parameters: atNews('?story=race'),
  play: async (context) => {
    await expect(
      await page(context).findByRole('button', { name: storyText(context, 'newsFeed.next') }),
    ).toBeDisabled();
  },
};

export const NewsStoryGone: Story = {
  parameters: atNews('?story=burnt'),
  play: (context) => expectText(context, 'errors.breachStoryGone'),
};

export const NewsStoryChallenge: Story = {
  parameters: atNews('?story=fleet'),
  play: async (context) => {
    await press(context, 'breach.changeStory');
    await expectText(context, 'hacking.startNow');
  },
};

export const ChangingNewsStory: Story = {
  parameters: atNews('?story=water'),
  play: async (context) => {
    await expect(await openEditor(context)).toHaveValue('Water rationing ends');
  },
};

export const NewsStoryChanged: Story = {
  parameters: atNews('?story=water'),
  play: async (context) => {
    await typeTitleAndSave(context);
    await expectText(context, 'breach.storyChanged');
  },
};

export const NewsStoryChangedMeanwhile: Story = {
  parameters: atNews('?story=water', {
    interruptions: {
      'POST /breach/news/water/changes': { status: 409, code: 'errors.changedOnAnotherDevice' },
    },
  }),
  play: async (context) => {
    await typeTitleAndSave(context);
    await expectText(context, 'common.reload');
  },
};

export const LeavingUnsavedNewsStory: Story = {
  parameters: atNews('?story=water'),
  play: async (context) => {
    await userEvent.type(await openEditor(context), '!');
    await press(context, 'breach.leave');
    await expectText(context, 'unsaved.question');
  },
};

const planting: FakePlanting = { networkId: enemyNet.code, level: 5 };
const wonPlanting: FakePlanting = { ...planting, isOpen: true };

function atPlanting(breaches: FakeBreachesScenario = {}) {
  return atNews('?plant=1', { planting, ...breaches });
}

async function plantStory(context: StoryContext) {
  await typeInto(context, 'news.title', 'Dock 9 is closed');
  await typeInto(context, 'news.byline', 'Port Authority');
  await press(context, 'breach.plantStory');
}

export const NewsWithPlanting: Story = {
  parameters: atNews('', { planting }),
  play: (context) => expectText(context, 'breach.plantStory'),
};

export const PlantingProtected: Story = {
  parameters: atPlanting(),
  play: (context) => expectText(context, 'breach.plantingProtected'),
};

export const PlantingWithLevel: Story = {
  parameters: atPlanting({ showsLevels: true }),
  play: async (context) => {
    const mark = storyText(context, 'encryption.lockLevel').replace('{0}', '5');
    await expect(await page(context).findByText(mark)).toBeVisible();
  },
};

export const PlantingChallenge: Story = {
  parameters: atPlanting(),
  play: async (context) => {
    await press(context, 'hacking.startChallenge');
    await expectText(context, 'hacking.startNow');
  },
};

export const PlantingNotAllowed: Story = {
  parameters: atNews('?plant=1'),
  play: (context) => expectText(context, 'errors.plantingNotAllowed'),
};

export const PlantingStory: Story = {
  parameters: atPlanting({ planting: wonPlanting }),
  play: (context) => expectText(context, 'news.bylineHint'),
};

export const StoryPlanted: Story = {
  parameters: atPlanting({ planting: wonPlanting }),
  play: async (context) => {
    await plantStory(context);
    await waitFor(() =>
      expect(page(context).getByText(storyText(context, 'breach.storyPlanted'))).toBeVisible(),
    );
  },
};

export const PlantingRefused: Story = {
  parameters: atPlanting({
    planting: wonPlanting,
    interruptions: {
      'POST /breach/news/planting/stories': { status: 409, code: 'errors.plantedStoryLive' },
    },
  }),
  play: async (context) => {
    await plantStory(context);
    await expectText(context, 'errors.plantedStoryLive');
  },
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

function atInbox(search = '', breaches: FakeBreachesScenario = {}) {
  return at({ session: breached, nodes, ...breaches }, {}, `?node=${openInbox.nodeId}${search}`);
}

export const OpenInbox: Story = {
  parameters: atInbox(),
  play: async (context) => {
    await expectText(context, 'breach.hidden');
    await expect(await page(context).findByRole('link', { name: /Supply run/ })).toBeVisible();
  },
};

export const OpenInboxWithLevels: Story = {
  parameters: atInbox('', { showsLevels: true }),
  play: async (context) => {
    const mark = storyText(context, 'encryption.lockLevel').replace('{0}', '4');
    await expect(await page(context).findByText(mark)).toBeVisible();
  },
};

export const SentMessages: Story = {
  parameters: atInbox('&view=sent'),
  play: async (context) => {
    await expect(await page(context).findByRole('link', { name: /On my way/ })).toBeVisible();
  },
};

export const EmptyInbox: Story = {
  parameters: atInbox('', { nodes: [{ ...openInbox, messages: [] }] }),
  play: (context) => expectText(context, 'mailbox.emptyInbox'),
};

export const NothingSent: Story = {
  parameters: atInbox('&view=sent', { nodes: [{ ...openInbox, messages: [] }] }),
  play: (context) => expectText(context, 'breach.noSentMessages'),
};

export const MessagesOnPages: Story = {
  parameters: atInbox('', {
    nodes: [
      {
        ...openInbox,
        messages: Array.from({ length: 25 }, (_, index) => ({
          placeId: `message-${index}`,
          title: `Report ${25 - index}`,
          body: 'All quiet.',
          addresses: ['rook@enemy'],
        })),
      },
    ],
  }),
  play: async (context) => {
    await userEvent.click(
      await page(context).findByRole('link', { name: storyText(context, 'mailbox.nextPage') }),
    );
    await expect(await page(context).findByText('Report 1')).toBeVisible();
  },
};

export const LockedMessageChallenge: Story = {
  parameters: atInbox(),
  play: async (context) => {
    await userEvent.click(await page(context).findByRole('button', { name: /command@enemy/ }));
    await expectText(context, 'hacking.startNow');
  },
};

export const OpenMessage: Story = {
  parameters: atInbox('&message=supply', { datapadName }),
  play: async (context) => {
    await expect(await page(context).findByRole('heading', { name: 'Dock map' })).toBeVisible();
  },
};

export const OpenSentMessage: Story = {
  parameters: atInbox('&view=sent&message=reply', { datapadName }),
  play: async (context) => {
    await expect(await page(context).findByText(/nobody@enemy/)).toBeVisible();
  },
};

export const LongMessage: Story = {
  parameters: atInbox('&message=long', {
    datapadName,
    nodes: [
      {
        ...openInbox,
        messages: [
          {
            placeId: 'long',
            title: 'A report with a very long title that does not fit on one line of a small phone',
            body: Array.from({ length: 40 }, (_, day) => `Day ${day + 1}: all is quiet.`).join(
              '\n\n',
            ),
            addresses: ['a-watcher-with-quite-a-long-name-on-the-outer-ring@enemy'],
          },
        ],
      },
    ],
  }),
  play: async (context) => {
    await expect(await page(context).findByText('Day 40: all is quiet.')).toBeInTheDocument();
  },
};

export const MessageWithoutADatapad: Story = {
  parameters: atInbox('&message=supply'),
  play: (context) => expectText(context, 'breach.chooseDatapadForMessage'),
};

export const AttachmentCopied: Story = {
  parameters: atInbox('&message=supply', { datapadName }),
  play: async (context) => {
    const name = `${storyText(context, 'breach.copyToDatapad')}: Dock map`;
    await userEvent.click(await page(context).findByRole('button', { name }));
    const text = storyText(context, 'breach.copied').replace('{0}', () => datapadName);
    await expect(await page(context).findByText(text)).toBeVisible();
  },
};

export const MessageLocked: Story = {
  parameters: atInbox('&message=orders'),
  play: (context) => expectText(context, 'errors.breachMessageLocked'),
};

export const MessageGone: Story = {
  parameters: atInbox('&message=burnt'),
  play: (context) => expectText(context, 'errors.breachMessageGone'),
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
