import { defineMain } from '@storybook/react-vite/node';
import { msw } from 'msw/vite';
import { keepFetchLocal } from './localOnlyFetch.ts';

keepFetchLocal();

export default defineMain({
  framework: '@storybook/react-vite',
  stories: ['../stories/**/*.stories.tsx'],
  addons: ['storybook-addon-pseudo-states'],
  core: { disableTelemetry: true },
  typescript: { reactDocgen: false },
  viteFinal: (config) => ({
    ...config,
    plugins: [...(config.plugins ?? []), msw({ mode: 'worker-only' })],
  }),
});
