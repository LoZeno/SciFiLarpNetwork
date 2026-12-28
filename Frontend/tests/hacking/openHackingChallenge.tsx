import { act, fireEvent, render, screen } from '@testing-library/react';
import { Link, Route, Routes } from 'react-router-dom';
import { vi } from 'vitest';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import type { Locale } from '../../src/i18n/messages';
import { SignedInFrame } from '../../src/signedIn/SignedInFrame';
import {
  FakeHackingChallenges,
  type FakeHackingChallengesOptions,
} from '../../stories/fakeApi/fakeHackingChallenges';
import { DataMemoryRouter } from '../../stories/support/DataMemoryRouter';
import { HackingTargetPage } from '../../stories/support/HackingTargetPage';
import { stubDeviceServer } from '../device/deviceTestServer';
import { QuietLiveUpdates } from '../signedIn/QuietLiveUpdates';
import { signedInServer } from '../signedIn/openSignedIn';

const stepMs = 100;

/** Lets `ms` pass in short steps, because the screen is drawn again only after each of them. */
export async function pass(ms: number) {
  for (let left = ms; left > 0; left -= stepMs) {
    await act(() => vi.advanceTimersByTimeAsync(Math.min(left, stepMs)));
  }
}

/** The connection between the client and the server, which a test can slow down or cut. */
export interface Network {
  /** How long each answer takes. */
  latencyMs: number;
  /** The end of the addresses that take 4 seconds more than the others; `null` for none. */
  slowAddress: string | null;
  isDown: boolean;
}

function addressOf(input: Parameters<typeof fetch>[0]): string {
  return input instanceof Request ? input.url : input.toString();
}

/** Puts `network` between the client and the stubbed server. Nothing passes while it is down, in either direction. */
function putBetween(network: Network) {
  const answer = globalThis.fetch;
  vi.stubGlobal('fetch', async (...request: Parameters<typeof fetch>) => {
    if (network.isDown) {
      throw new TypeError('Failed to fetch');
    }
    const isSlow =
      network.slowAddress !== null && addressOf(request[0]).endsWith(network.slowAddress);
    await new Promise((resolve) =>
      setTimeout(resolve, network.latencyMs / 2 + (isSlow ? 4_000 : 0)),
    );
    const response = await answer(...request);
    await new Promise((resolve) => setTimeout(resolve, network.latencyMs / 2));
    if (network.isDown) {
      throw new TypeError('Failed to fetch');
    }
    return response;
  });
}

/** Opens a page with something to hack. Needs fake timers. */
export async function openTargetPage(
  options: FakeHackingChallengesOptions = {},
  {
    locale = 'en',
    prepare = () => undefined,
    ...page
  }: Parameters<typeof HackingTargetPage>[0] & {
    readonly locale?: Locale;
    readonly prepare?: (server: FakeHackingChallenges) => void;
  } = {},
) {
  const server = new FakeHackingChallenges(options);
  prepare(server);
  const requests = stubDeviceServer(signedInServer({ hackingChallenges: server }));
  const network: Network = { latencyMs: 0, slowAddress: null, isDown: false };
  putBetween(network);
  render(
    <LocaleProvider initialLocale={locale}>
      <QuietLiveUpdates>
        <DataMemoryRouter initialEntries={['/networks/public/target']}>
          <Routes>
            <Route element={<SignedInFrame />}>
              <Route path="/networks/:code/target" element={<HackingTargetPage {...page} />} />
              <Route
                path="/about"
                element={<Link to="/networks/public/target">Back to the target</Link>}
              />
            </Route>
            <Route path="*" element={null} />
          </Routes>
        </DataMemoryRouter>
      </QuietLiveUpdates>
    </LocaleProvider>,
  );
  for (let step = 0; screen.queryByRole('button', { name: 'Hack' }) === null; step += 1) {
    if (step === 50) {
      throw new Error('The page with the target does not open.');
    }
    await pass(100);
  }
  await pass(100);
  return { server, requests, network };
}

export function click(name: string | RegExp) {
  fireEvent.click(screen.getByRole('button', { name }));
}

/** Goes to the About page, which keeps the character's session. */
export function openAbout() {
  fireEvent.click(screen.getByRole('link', { name: 'About' }));
}

export async function comeBack() {
  fireEvent.click(screen.getByRole('link', { name: 'Back to the target' }));
  await pass(1_000);
}

export async function openStart(...args: Parameters<typeof openTargetPage>) {
  const opened = await openTargetPage(...args);
  click('Hack');
  await pass(1_000);
  return opened;
}

export async function startGame(...args: Parameters<typeof openTargetPage>) {
  const opened = await openStart(...args);
  click('Start');
  await pass(50);
  return opened;
}

export function terminal() {
  return screen.getByRole('group', { name: 'Fictional terminal display' });
}

export function type(key: string) {
  fireEvent.keyDown(terminal(), { key });
}

/** Waits until the server lets keys in, and then types the hit key `count` times. */
export async function makeHits(count: number) {
  await pass(1_000);
  for (let hit = 0; hit < count; hit += 1) {
    type('a');
  }
  await pass(500);
}

/** Types the hit key at the given pace for `seconds`. */
export async function typeFor(seconds: number, keysPerSecond: number) {
  for (let key = 0; key < seconds * keysPerSecond; key += 1) {
    type('a');
    await pass(1_000 / keysPerSecond);
  }
}
