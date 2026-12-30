import { fireEvent, render, screen } from '@testing-library/react';
import { Route, Routes } from 'react-router-dom';
import { AppRouter } from '../../src/app/AppRouter';
import { HackingAccessPage } from '../../src/breaches/HackingAccessPage';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import type { Locale } from '../../src/i18n/messages';
import { FakeBreaches, type FakeBreachesOptions } from '../../stories/fakeApi/fakeBreaches';
import {
  FakeHackingChallenges,
  type FakeHackingChallengesOptions,
} from '../../stories/fakeApi/fakeHackingChallenges';
import { BreachTestPlace } from '../../stories/support/BreachTestPlace';
import { DataMemoryRouter } from '../../stories/support/DataMemoryRouter';
import { stubDeviceServer, type TestNetwork } from '../device/deviceTestServer';
import { click, pass } from '../hacking/openHackingChallenge';
import { QuietLiveUpdates } from '../signedIn/QuietLiveUpdates';

const networks: readonly TestNetwork[] = [
  { networkId: 'enemy', code: 'enemy', name: 'Enemy Net', theme: 'red' },
  { networkId: 'other', code: 'other', name: 'Other Net', theme: 'blue' },
];

interface Setting {
  readonly breaches?: FakeBreachesOptions;
  readonly challenges?: FakeHackingChallengesOptions;
  readonly locale?: Locale;
  readonly path?: string;
  /** Adds something to hack and a form inside the breached network; the screens around the page are missing then. */
  readonly hasTestPlace?: boolean;
  readonly prepare?: (breaches: FakeBreaches) => void;
}

/** Opens the hacking access of the enemy's network. Needs fake timers. */
export async function openAccess({
  breaches: options = {},
  challenges = { requiredHits: 3 },
  locale = 'en',
  path = '/networks/enemy/hacking-access',
  hasTestPlace = false,
  prepare = () => undefined,
}: Setting = {}) {
  const breaches = new FakeBreaches(options);
  prepare(breaches);
  const hackingChallenges = new FakeHackingChallenges(challenges);
  hackingChallenges.whenOpened((targetId) => breaches.breach(targetId));
  hackingChallenges.whenFailed((targetId, seconds) => breaches.coolDown(targetId, seconds));
  const requests = stubDeviceServer({
    registered: true,
    deviceNetworks: networks,
    breaches,
    hackingChallenges,
  });
  render(
    <LocaleProvider initialLocale={locale}>
      <QuietLiveUpdates>
        <DataMemoryRouter initialEntries={[path]}>
          {hasTestPlace ? (
            <Routes>
              <Route
                path="/networks/:code/hacking-access"
                element={<HackingAccessPage places={(place) => <BreachTestPlace {...place} />} />}
              />
              <Route path="*" element={<p>Another screen</p>} />
            </Routes>
          ) : (
            <AppRouter />
          )}
        </DataMemoryRouter>
      </QuietLiveUpdates>
    </LocaleProvider>,
  );
  await pass(1_000);
  return { breaches, hackingChallenges, requests };
}

/** Opens the page inside a network that is already breached. */
export function openBreached(setting: Setting = {}) {
  return openAccess({
    ...setting,
    breaches: { ...setting.breaches, session: { networkId: 'enemy', isBreached: true } },
  });
}

export async function identifyWithCode() {
  click('Type access code');
  fireEvent.change(screen.getByLabelText('Access code'), { target: { value: 'k7qm 3xrp' } });
  click('Connect');
  await pass(1_000);
}

/** Starts the challenge of the network, for a hacker who has said who they are. */
export async function startNetworkChallenge() {
  click('Start hacking');
  await pass(1_000);
  click('Start');
  await pass(100);
}

export async function chooseDatapad(code: string) {
  click('Type access code');
  fireEvent.change(screen.getByLabelText('Datapad access code'), { target: { value: code } });
  click('Choose datapad');
  await pass(1_000);
}

export function headings(): readonly (string | null)[] {
  return screen.getAllByRole('heading').map((heading) => heading.textContent);
}
