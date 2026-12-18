import type { Decorator } from '@storybook/react-vite';
import { networkTheme } from '../../src/themes/networkThemes';
import { storyThemeName } from './playerStory';
import './inChosenTheme.css';

/**
 * Shows a shared component that has no network on the HUD backdrop of the toolbar's theme, resolved as the
 * application resolves a network's theme. It sets no layout, so the component keeps its own.
 */
export const inChosenTheme: Decorator = (Story, context) => (
  <div
    className="story-theme-backdrop"
    data-theme={networkTheme(storyThemeName(context.globals)).name}
  >
    <Story />
  </div>
);
