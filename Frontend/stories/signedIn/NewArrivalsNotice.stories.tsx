import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, waitFor, within } from 'storybook/test';
import { characterFeatureRoutes } from '../../src/networks/characterFeatures';
import { CharacterHomePage } from '../../src/networks/CharacterHomePage';
import { networkSelectionPath } from '../../src/networks/deviceNetworks';
import type { FakeApiScenario } from '../fakeApi/FakeApiScenario';
import { breachAlert, breachAlertsFeature, remoteAlert } from '../fakeApi/fakeBreachAlerts';
import { mailboxFeature, receivedMessage } from '../fakeApi/fakeMailbox';
import { newsFeature, newsStory } from '../fakeApi/fakeNews';
import { playerStory, receiveArrivals, storyLocale, storyText } from '../support/playerStory';

const meta = {
  title: 'Player/New arrivals notice',
  component: CharacterHomePage,
  args: { featureRoutes: characterFeatureRoutes },
} satisfies Meta<typeof CharacterHomePage>;

export default meta;
type Story = StoryObj<typeof meta>;

function messages(count: number) {
  return Array.from({ length: count }, (_, index) =>
    receivedMessage({
      messageId: `message-${index}`,
      sentAtUtc: new Date(Date.UTC(2026, 5, 1, 10, index)).toISOString(),
    }),
  );
}

function stories(count: number) {
  return Array.from({ length: count }, (_, index) => newsStory({ storyId: `story-${index}` }));
}

function at(arrivals: FakeApiScenario['arrivals'], networkName = 'Public Net') {
  return playerStory({
    route: {
      isSignedInPage: true,
      path: `${networkSelectionPath}/:code/home`,
      url: `${networkSelectionPath}/public/home`,
    },
    fakeApi: {
      device: [{ code: 'public', name: networkName }],
      session: {
        title: 'Captain',
        name: 'Kira',
        inboxAddress: '#kira@public',
        features: [mailboxFeature, newsFeature, breachAlertsFeature],
      },
      ...(arrivals === undefined ? {} : { arrivals }),
    },
  });
}

/** Lets the arrivals in, and waits for the notice with this text in the toolbar's language. */
async function expectNotice(context: StoryContext, texts: { en: string; it: string }) {
  await within(context.canvasElement).findByRole('heading', { name: 'Captain Kira' });
  await receiveArrivals();
  const status = await within(context.canvasElement).findByText(
    texts[storyLocale(context.globals)],
    {
      selector: '[role="status"]',
    },
  );
  await expect(status).toBeInTheDocument();
}

function closeButton(context: StoryContext) {
  return within(context.canvasElement).findByRole('button', {
    name: storyText(context, 'arrivals.close'),
  });
}

export const OneOfEach: Story = {
  parameters: at({ messages: messages(1), stories: stories(1) }),
  play: (context) =>
    expectNotice(context, {
      en: '1 new unread news; 1 new unread message',
      it: '1 nuova notizia non letta; 1 nuovo messaggio non letto',
    }),
};

export const Several: Story = {
  parameters: at({ messages: messages(12), stories: stories(3) }),
  play: (context) =>
    expectNotice(context, {
      en: '3 new unread news; 12 new unread messages',
      it: '3 nuove notizie non lette; 12 nuovi messaggi non letti',
    }),
};

/** An alert comes first, and says what happened (SPEC-70). */
export const BreachAlert: Story = {
  parameters: at({ alerts: [breachAlert()] }),
  play: (context) =>
    expectNotice(context, {
      en: 'Terminal Cargo bay 3 has been breached',
      it: 'Il terminale Cargo bay 3 è stato violato',
    }),
};

export const RemoteBreachAlert: Story = {
  parameters: at({ alerts: [remoteAlert()] }),
  play: (context) =>
    expectNotice(context, { en: 'Unidentified access', it: 'Accesso non identificato' }),
};

export const AlertsNewsAndMessages: Story = {
  parameters: at({
    alerts: [breachAlert(), breachAlert({ alertId: 'alert-2' })],
    messages: messages(12),
    stories: stories(3),
  }),
  play: (context) =>
    expectNotice(context, {
      en: '2 breach alerts; 3 new unread news; 12 new unread messages',
      it: '2 avvisi di violazione; 3 nuove notizie non lette; 12 nuovi messaggi non letti',
    }),
};

export const NewsOnly: Story = {
  parameters: at({ stories: stories(2) }),
  play: (context) =>
    expectNotice(context, { en: '2 new unread news', it: '2 nuove notizie non lette' }),
};

export const MessagesOnly: Story = {
  parameters: at({ messages: messages(2) }),
  play: (context) =>
    expectNotice(context, { en: '2 new unread messages', it: '2 nuovi messaggi non letti' }),
};

export const LongNetworkName: Story = {
  parameters: at(
    { messages: messages(12), stories: stories(3) },
    'Outer Rim Harbour Authority and Free Traders Exchange',
  ),
  play: Several.play!,
};

export const Closed: Story = {
  parameters: at({ messages: messages(1) }),
  play: async (context) => {
    await expectNotice(context, { en: '1 new unread message', it: '1 nuovo messaggio non letto' });
    await userEvent.click(await closeButton(context));
    await waitFor(() =>
      expect(context.canvasElement.querySelector('.bar-notice-box')).not.toBeInTheDocument(),
    );
  },
};
