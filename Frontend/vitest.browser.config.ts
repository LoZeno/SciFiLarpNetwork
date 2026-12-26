import { storybookTest } from '@storybook/addon-vitest/vitest-plugin';
import { playwright } from '@vitest/browser-playwright';
import { defineConfig, type TestProjectInlineConfiguration } from 'vitest/config';
import { appVersionDefine } from './scripts/app-version.mjs';

interface StoryRun {
  readonly name: string;
  readonly globals: { readonly theme: string; readonly language: string };
  readonly setupFiles: string[];
}

const canCollectGarbage = './tests/storiesBrowser/canCollectGarbage.ts';
const failOnConsoleError = './tests/storiesBrowser/failOnConsoleError.ts';
const waitForBusyBrowser = './tests/storiesBrowser/waitForBusyBrowser.ts';
const windowWithoutFocus = './tests/storiesBrowser/windowWithoutFocus.ts';

function storyRun({ name, globals, setupFiles }: StoryRun): TestProjectInlineConfiguration {
  return {
    plugins: [storybookTest({ configDir: '.storybook', initialGlobals: globals })],
    define: appVersionDefine({ requireCommit: false }),
    test: {
      name,
      setupFiles,
      browser: {
        enabled: true,
        headless: true,
        provider: playwright({ launchOptions: { args: ['--js-flags=--expose-gc'] } }),
        instances: [{ browser: 'chromium' }],
        screenshotFailures: false,
      },
    },
  };
}

export default defineConfig({
  test: {
    projects: [
      storyRun({
        name: 'English, Blue',
        globals: { theme: 'blue', language: 'en' },
        setupFiles: [canCollectGarbage, failOnConsoleError, waitForBusyBrowser],
      }),
      storyRun({
        name: 'Italian, Red, window without focus',
        globals: { theme: 'red', language: 'it' },
        setupFiles: [canCollectGarbage, failOnConsoleError, waitForBusyBrowser, windowWithoutFocus],
      }),
    ],
  },
});
