import { lazy, Suspense } from 'react';
import { Navigate, Route, Routes } from 'react-router-dom';
import { AboutPage } from '../about/AboutPage';
import { aboutPath } from '../about/serverAbout';
import { ContactsPage } from '../contacts/ContactsPage';
import { DeviceGate } from '../device/DeviceGate';
import { DeviceRegistrationPage } from '../device/DeviceRegistrationPage';
import { deviceRegistrationPath } from '../device/deviceApi';
import { CharacterHomePage } from '../networks/CharacterHomePage';
import { CreateCredentialsPage } from '../networks/CreateCredentialsPage';
import { networkSelectionPath } from '../networks/deviceNetworks';
import { NetworkSelectionPage } from '../networks/NetworkSelectionPage';
import { NetworkSignInPage } from '../networks/NetworkSignInPage';
import { apiBrowserPath } from './apiBrowserPath';
import { App } from './App';

const TheatricalHackingTestPage = lazy(() =>
  import('../hacking/TheatricalHackingTestPage').then((module) => ({
    default: module.TheatricalHackingTestPage,
  })),
);
const ThemeBackgroundsTestPage = lazy(() =>
  import('../themes/ThemeBackgroundsTestPage').then((module) => ({
    default: module.ThemeBackgroundsTestPage,
  })),
);

export function AppRouter() {
  return (
    <Routes>
      <Route
        path="/theatrical-hacking-test"
        element={
          <Suspense fallback={null}>
            <TheatricalHackingTestPage />
          </Suspense>
        }
      />
      <Route
        path="/theme-backgrounds-test"
        element={
          <Suspense fallback={null}>
            <ThemeBackgroundsTestPage />
          </Suspense>
        }
      />
      <Route path={aboutPath} element={<AboutPage />} />
      <Route path={deviceRegistrationPath} element={<DeviceRegistrationPage />} />
      <Route path={networkSelectionPath} element={<NetworkSelectionPage />} />
      <Route path={`${networkSelectionPath}/:code/sign-in`} element={<NetworkSignInPage />} />
      <Route
        path={`${networkSelectionPath}/:code/create-credentials`}
        element={<CreateCredentialsPage />}
      />
      <Route path={`${networkSelectionPath}/:code/home`} element={<CharacterHomePage />} />
      <Route path={`${networkSelectionPath}/:code/contacts`} element={<ContactsPage />} />
      <Route
        path={apiBrowserPath}
        element={
          <DeviceGate>
            <App />
          </DeviceGate>
        }
      />
      <Route path="*" element={<Navigate to={networkSelectionPath} replace />} />
    </Routes>
  );
}
