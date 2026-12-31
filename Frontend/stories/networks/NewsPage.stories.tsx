import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, waitFor, within } from 'storybook/test';
import type { MessageKey } from '../../src/i18n/messages';
import { networkSelectionPath } from '../../src/networks/deviceNetworks';
import { NewsPage } from '../../src/news/NewsPage';
import { failure, type FakeNetwork, type FakeNewsScenario } from '../fakeApi/FakeApiScenario';
import { newsFeature, newsStory, type FakeNewsStory } from '../fakeApi/fakeNews';
import { playerStory, storyText } from '../support/playerStory';

const meta = {
  title: 'Player/News',
  component: NewsPage,
} satisfies Meta<typeof NewsPage>;

export default meta;
type Story = StoryObj<typeof meta>;

const publicNet: FakeNetwork = { code: 'public', name: 'Public Net' };

const fleet = newsStory({
  body:
    '## Breaking\nThe fleet arrives **tonight** at pier 7.\n- Keep the dock clear\n' +
    '- Bring your *papers*',
  media: { mediaId: 'media-fleet', text: 'The fleet over the harbour', kind: 'picture' },
});

const stories: readonly FakeNewsStory[] = [
  fleet,
  newsStory({
    storyId: 'story-harbour',
    title: 'Harbour closed until further notice, says the harbour master in a very long statement',
    displayAuthor: 'Harbour Authority of the Outer Rim',
    body: 'Nobody leaves.',
    startsAtUtc: '2026-05-30T18:00:00Z',
    readVersion: 1,
  }),
  newsStory({
    storyId: 'story-market',
    title: 'Market day',
    displayAuthor: null,
    body: 'Fresh fruit again.',
    startsAtUtc: '2026-05-28T07:15:00Z',
  }),
];

const manyStories = Array.from({ length: 30 }, (_, index) =>
  newsStory({
    storyId: `story-${String(index).padStart(2, '0')}`,
    title: `Report ${index + 1}`,
    startsAtUtc: new Date(Date.UTC(2026, 4, 1, 8, index)).toISOString(),
    readVersion: index % 3 === 0 ? 0 : 1,
  }),
);

function at(news: FakeNewsScenario, openStory?: string) {
  return playerStory({
    route: {
      path: `${networkSelectionPath}/:code/news`,
      isSignedInPage: true,
      url: `${networkSelectionPath}/${publicNet.code}/news`,
      ...(openStory === undefined ? {} : { search: `?story=${openStory}` }),
    },
    fakeApi: {
      device: [publicNet],
      session: { title: 'Captain', name: 'Kira', features: [newsFeature] },
      news,
    },
  });
}

/** The whole document, since a story opens in front of the page. */
function page(context: StoryContext) {
  return within(context.canvasElement.ownerDocument.body);
}

/** Looks the text up on every try: the first live signal reads the page again, which draws the same text anew. */
async function expectText(context: StoryContext, key: MessageKey) {
  await waitFor(() => expect(page(context).getByText(storyText(context, key))).toBeVisible());
}

function button(context: StoryContext, key: MessageKey) {
  return page(context).findByRole('button', { name: storyText(context, key) });
}

export const Loading: Story = {
  parameters: at({ pending: true }),
  play: (context) => expectText(context, 'common.loading'),
};

export const Failed: Story = {
  parameters: at({ failure: failure(500, 'errors.requestFailed') }),
  play: (context) => expectText(context, 'errors.requestFailed'),
};

export const NoNews: Story = {
  parameters: at({}),
  play: (context) => expectText(context, 'newsFeed.empty'),
};

export const Headlines: Story = {
  parameters: at({ stories }),
  play: async (context) => {
    await expect(await page(context).findByText('Market day')).toBeVisible();
  },
};

/** Only the headlines scroll. */
export const ManyHeadlines: Story = {
  parameters: at({ stories: manyStories }),
  play: async (context) => {
    await expect(await page(context).findByText('Report 30')).toBeVisible();
  },
};

export const OpenStory: Story = {
  parameters: at({ stories }, fleet.storyId),
  play: async (context) => {
    await expect(
      await page(context).findByRole('img', { name: 'The fleet over the harbour' }),
    ).toBeVisible();
  },
};

export const NextStory: Story = {
  parameters: at({ stories }, fleet.storyId),
  play: async (context) => {
    await page(context).findByText('tonight');
    await userEvent.click(await button(context, 'newsFeed.next'));
    await expect(await page(context).findByText('Nobody leaves.')).toBeVisible();
  },
};

export const SingleStory: Story = {
  parameters: at({ stories: [fleet] }, fleet.storyId),
  play: async (context) => {
    await page(context).findByText('tonight');
    await expect(await button(context, 'newsFeed.next')).toBeDisabled();
  },
};

/** A story of its own: a late request of the example before, which opens `fleet`, would end that one too early. */
const ending = newsStory({ ...fleet, storyId: 'story-ending' });

export const EndedWhileOpen: Story = {
  parameters: at({ stories: [ending, ...stories.slice(1)], endsOnceRead: true }, ending.storyId),
  play: (context) => expectText(context, 'newsFeed.endedDetails'),
};

const planted = newsStory({
  storyId: 'story-planted',
  title: 'Reactor leaks',
  displayAuthor: 'Admiral Holt',
  body: 'Leave the station **now**.',
  startsAtUtc: '2026-06-01T11:00:00Z',
  plantedAtLevel: 3,
});

async function checkOpenStory(context: StoryContext) {
  await userEvent.click(await button(context, 'newsFeed.flagAsFake'));
  const question = await page(context).findByRole('dialog', {
    name: storyText(context, 'newsFeed.flagConfirmation').replace('{0}', planted.title),
  });
  await userEvent.click(
    within(question).getByRole('button', { name: storyText(context, 'newsFeed.flagAsFake') }),
  );
}

export const FlaggedHeadline: Story = {
  parameters: at({ stories: [{ ...planted, isFlaggedAsFake: true }, ...stories] }),
  play: (context) => expectText(context, 'newsFeed.flaggedAsFake'),
};

export const FlaggedStory: Story = {
  parameters: at({ stories: [{ ...planted, isFlaggedAsFake: true }] }, planted.storyId),
  play: async (context) => {
    await expect(
      await page(context).findByRole('heading', {
        name: storyText(context, 'newsFeed.flaggedAsFake'),
      }),
    ).toBeVisible();
  },
};

export const FlagConfirmation: Story = {
  parameters: at({ stories: [planted], cybersecurityLevel: 3 }, planted.storyId),
  play: async (context) => {
    await userEvent.click(await button(context, 'newsFeed.flagAsFake'));
    await expect(await button(context, 'common.cancel')).toBeVisible();
  },
};

export const StoryProvenFake: Story = {
  parameters: at({ stories: [planted], cybersecurityLevel: 3 }, planted.storyId),
  play: async (context) => {
    await checkOpenStory(context);
    await expect(
      await page(context).findByRole('heading', {
        name: storyText(context, 'newsFeed.flaggedAsFake'),
      }),
    ).toBeVisible();
  },
};

export const NoProofFound: Story = {
  parameters: at({ stories: [planted], cybersecurityLevel: 2 }, planted.storyId),
  play: async (context) => {
    await checkOpenStory(context);
    await expectText(context, 'newsFeed.noProof');
  },
};

export const NotInTheNews: Story = {
  parameters: at({ stories }, 'story-gone'),
  play: (context) => expectText(context, 'newsFeed.notInTheNews'),
};

export const StoryFailed: Story = {
  parameters: at(
    {
      stories: stories.slice(1),
      interruptions: { 'GET /:id': { status: 500, code: 'errors.requestFailed' } },
    },
    fleet.storyId,
  ),
  play: (context) => expectText(context, 'errors.requestFailed'),
};
