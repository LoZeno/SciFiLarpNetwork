import type { Decorator, Parameters, StoryContext } from '@storybook/react-vite';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import { isLocale, translate, type Locale, type MessageKey } from '../../src/i18n/messages';
import { defaultNetworkThemeName } from '../../src/themes/networkThemes';
import type { FakeApiScenario } from '../fakeApi/FakeApiScenario';

/** Where a story starts: the route pattern its screen is mounted on, and the address it opens. */
export interface StoryRoute {
  readonly path: string;
  readonly url: string;
  /** Navigation state the address is opened with, as another page would pass it. */
  readonly state?: unknown;
}

export interface PlayerStoryParameters {
  readonly route: StoryRoute;
  readonly fakeApi?: FakeApiScenario;
}

export function playerStory(parameters: PlayerStoryParameters): Parameters {
  return parameters;
}

export function scenarioOf(parameters: Parameters): FakeApiScenario {
  return (parameters as Partial<PlayerStoryParameters>).fakeApi ?? {};
}

export function storyLocale(globals: StoryContext['globals']): Locale {
  const language: unknown = globals.language;
  return typeof language === 'string' && isLocale(language) ? language : 'en';
}

export function storyThemeName(globals: StoryContext['globals']): string {
  const theme: unknown = globals.theme;
  return typeof theme === 'string' ? theme : defaultNetworkThemeName;
}

/** The text of `key` in the language chosen in the toolbar, for play functions. */
export function storyText(context: Pick<StoryContext, 'globals'>, key: MessageKey): string {
  return translate(storyLocale(context.globals), key);
}

let chosenTheme = defaultNetworkThemeName;

/** The theme chosen in the toolbar, read by the fake API whenever it lists networks. */
export function currentStoryTheme(): string {
  return chosenTheme;
}

/** Shows where a screen sent the player, in place of the page at that address. */
function WentTo() {
  const location = useLocation();
  return (
    <p className="notice" role="status">
      Went to <code>{location.pathname}</code>
    </p>
  );
}

/**
 * Mounts the story at its route, in the toolbar's language. A new language or theme remounts the screen, so it
 * loads its data again through the fake API.
 */
export const withPlayerStory: Decorator = (Story, context) => {
  const locale = storyLocale(context.globals);
  chosenTheme = storyThemeName(context.globals);
  const route = (context.parameters as Partial<PlayerStoryParameters>).route ?? {
    path: '/',
    url: '/',
  };

  return (
    <LocaleProvider key={`${locale}-${chosenTheme}`} initialLocale={locale}>
      <MemoryRouter initialEntries={[{ pathname: route.url, state: route.state }]}>
        <Routes>
          <Route path={route.path} element={<Story />} />
          <Route path="*" element={<WentTo />} />
        </Routes>
      </MemoryRouter>
    </LocaleProvider>
  );
};
