import type { Decorator } from '@storybook/react-vite';
import { networkTheme } from '../../src/themes/networkThemes';
import { storyThemeName } from './playerStory';
import '../hud/frameGallery.css';

/**
 * Shows a shared component that has no network in the toolbar's theme, resolved as the application resolves a
 * network's theme.
 */
export const inChosenTheme: Decorator = (Story, context) => (
  <div className="frame-gallery" data-theme={networkTheme(storyThemeName(context.globals)).name}>
    <Story />
  </div>
);
