import type { Preview } from '@storybook/react-vite';
import { defaultNetworkThemeName, networkThemes } from '../src/themes/networkThemes';
import { fakeApiHandlers } from '../stories/fakeApi/fakeApiHandlers';
import { fakeBackend } from '../stories/fakeApi/fakeBackend';
import { sendFocusEventsWithoutWindowFocus } from '../stories/support/focusWithoutWindowFocus';
import { currentStoryTheme, scenarioOf, withPlayerStory } from '../stories/support/playerStory';
import '../src/styles.css';

sendFocusEventsWithoutWindowFocus();

const preview: Preview = {
  globalTypes: {
    theme: {
      description: "The theme of the stories' networks",
      toolbar: {
        title: 'Theme',
        icon: 'paintbrush',
        items: networkThemes.map((theme) => ({ value: theme.name, title: theme.name })),
        dynamicTitle: true,
      },
    },
    language: {
      description: 'The language of the screens',
      toolbar: {
        title: 'Language',
        icon: 'globe',
        items: [
          { value: 'en', title: 'English' },
          { value: 'it', title: 'Italiano' },
        ],
        dynamicTitle: true,
      },
    },
  },
  initialGlobals: { theme: defaultNetworkThemeName, language: 'en' },
  parameters: { layout: 'fullscreen' },
  decorators: [withPlayerStory],
  async beforeEach({ parameters }) {
    // Stories share the browser, and what one game left there would go on in the next story.
    window.localStorage.clear();
    (await fakeBackend()).resetHandlers(
      ...fakeApiHandlers(scenarioOf(parameters), currentStoryTheme),
    );
  },
};

export default preview;
