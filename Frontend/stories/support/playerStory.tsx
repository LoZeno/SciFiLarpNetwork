import type { Decorator, Parameters, StoryContext } from '@storybook/react-vite';
import { Navigate, Route, Routes, useLocation } from 'react-router-dom';
import { FORCE_REMOUNT } from 'storybook/internal/core-events';
import { addons } from 'storybook/preview-api';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import { LiveUpdatesContext } from '../../src/liveUpdates/liveUpdates';
import { isLocale, translate, type Locale, type MessageKey } from '../../src/i18n/messages';
import type { CharacterFeatureRoute } from '../../src/networks/characterFeatures';
import { SignedInFrame } from '../../src/signedIn/SignedInFrame';
import { defaultNetworkThemeName } from '../../src/themes/networkThemes';
import type { FakeApiScenario } from '../fakeApi/FakeApiScenario';
import { letArrivalsIn } from '../fakeApi/fakeArrivals';
import { FakeLiveUpdates } from '../fakeApi/fakeLiveUpdates';
import { DataMemoryRouter } from './DataMemoryRouter';

/** Stories have no hub to connect to; their live updates open and stay quiet until `receiveArrivals`. */
const storyLiveUpdates = new FakeLiveUpdates();

/** Lets the scenario's `arrivals` come in, with the live signals the server would send. */
export async function receiveArrivals(): Promise<void> {
  await letArrivalsIn();
  storyLiveUpdates.signalInboxChanged();
  storyLiveUpdates.signalFeedChanged();
  storyLiveUpdates.signalAlertsChanged();
}

/** Where a story starts:the route pattern its screen is mounted on, and the address it opens. */
export interface StoryRoute {
  readonly path: string;
  readonly url: string;
  /** The address's query, such as the view and the open message of the mailbox. */
  readonly search?: string;
  /** Navigation state the address is opened with, as another page would pass it. */
  readonly state?: unknown;
  /** Shows the screen inside the frame that the pages of a signed-in character share. */
  readonly isSignedInPage?: boolean;
  /** A page of the frame the story starts on, and which then opens `url`, as a link there would. */
  readonly openedFrom?: Pick<StoryRoute, 'path' | 'url'>;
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

let lastShown: { readonly storyId: string; readonly globals: string } | null = null;

/**
 * Records the story and toolbar globals now shown, and returns whether the toolbar changed while that same story
 * stayed open. Opening a story, even one last shown with other globals, renders it afresh and is no change.
 */
export function globalsChangedSince(storyId: string, globals: string): boolean {
  const changed = lastShown?.storyId === storyId && lastShown.globals !== globals;
  lastShown = { storyId, globals };
  return changed;
}

/**
 * Storybook only re-renders a story when the toolbar changes, without its play function, so a state reached
 * through play would fall back to the empty screen. Remounting runs `beforeEach`, the render and play again.
 */
function replayStory(storyId: string): void {
  queueMicrotask(() => addons.getChannel().emit(FORCE_REMOUNT, { storyId }));
}

/**
 * Mounts the story at its route, in the toolbar's language. A new language or theme replays the story, so the
 * screen loads its data again through the fake API and reaches its state again.
 */
export const withPlayerStory: Decorator = (Story, context) => {
  const locale = storyLocale(context.globals);
  chosenTheme = storyThemeName(context.globals);
  const route = (context.parameters as Partial<PlayerStoryParameters>).route ?? {
    path: '/',
    url: '/',
  };
  const { featureRoutes } = context.args as {
    readonly featureRoutes?: readonly CharacterFeatureRoute[];
  };
  const frameArgs = featureRoutes === undefined ? {} : { featureRoutes };
  if (globalsChangedSince(context.id, `${locale}-${chosenTheme}`)) {
    replayStory(context.id);
  }

  return (
    <LocaleProvider initialLocale={locale}>
      <LiveUpdatesContext value={storyLiveUpdates}>
        <DataMemoryRouter
          initialEntries={[
            {
              pathname: route.openedFrom?.url ?? route.url,
              search: route.openedFrom === undefined ? (route.search ?? '') : '',
              state: route.state,
            },
          ]}
        >
          <Routes>
            <Route
              element={route.isSignedInPage === true ? <SignedInFrame {...frameArgs} /> : null}
            >
              <Route path={route.path} element={<Story />} />
              {route.openedFrom !== undefined && (
                <Route path={route.openedFrom.path} element={<Navigate to={route.url} />} />
              )}
            </Route>
            <Route path="*" element={<WentTo />} />
          </Routes>
        </DataMemoryRouter>
      </LiveUpdatesContext>
    </LocaleProvider>
  );
};
