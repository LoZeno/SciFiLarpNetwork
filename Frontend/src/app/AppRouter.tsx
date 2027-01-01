import { lazy, Suspense, useRef } from 'react';
import { matchPath, Navigate, Route, Routes, type Location } from 'react-router-dom';
import { AboutPage } from '../about/AboutPage';
import { aboutPath } from '../about/serverAbout';
import { HackingAccessPage } from '../breaches/HackingAccessPage';
import { RemoteHackingPage } from '../breaches/RemoteHackingPage';
import { ContactsPage } from '../contacts/ContactsPage';
import { DatapadsPage } from '../datapads/DatapadsPage';
import { MailboxPage } from '../mailbox/MailboxPage';
import { ComputerPage } from '../computer/ComputerPage';
import { MedicalAnalysisPage } from '../medicalAnalysis/MedicalAnalysisPage';
import { DeviceGate } from '../device/DeviceGate';
import { DeviceRegistrationPage } from '../device/DeviceRegistrationPage';
import { deviceRegistrationPath } from '../device/deviceApi';
import { ScreenStage } from '../hud/ScreenStage';
import { IdentifyItemPage } from '../items/IdentifyItemPage';
import { IdentifySubstancePage } from '../substances/IdentifySubstancePage';
import { CharacterHomePage } from '../networks/CharacterHomePage';
import { CreateCredentialsPage } from '../networks/CreateCredentialsPage';
import { myProductsPath } from '../networks/characterFeatures';
import { networkSelectionPath, type DeviceNetwork } from '../networks/deviceNetworks';
import { LastNetworksContext } from '../networks/lastNetworks';
import { NetworkSelectionPage } from '../networks/NetworkSelectionPage';
import { NetworkSignInPage } from '../networks/NetworkSignInPage';
import { NewsPage } from '../news/NewsPage';
import { SignedInFrame } from '../signedIn/SignedInFrame';
import { BiochemistryLabPage } from '../workbenches/BiochemistryLabPage';
import { MedicalChemistryLabPage } from '../workbenches/MedicalChemistryLabPage';
import { MyProductsPage } from '../workbenches/MyProductsPage';
import { TechnicalWorkbenchPage } from '../workbenches/TechnicalWorkbenchPage';
import { apiBrowserPath } from './apiBrowserPath';
import { App } from './App';
import { StoragePage } from '../storage/StoragePage';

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

const signedInPages = [
  { path: `${networkSelectionPath}/:code/home`, element: <CharacterHomePage /> },
  { path: `${networkSelectionPath}/:code/mailbox`, element: <MailboxPage /> },
  { path: `${networkSelectionPath}/:code/news`, element: <NewsPage /> },
  { path: `${networkSelectionPath}/:code/contacts`, element: <ContactsPage /> },
  { path: `${networkSelectionPath}/:code/storage`, element: <StoragePage /> },
  { path: `${networkSelectionPath}/:code/datapads`, element: <DatapadsPage /> },
  { path: `${networkSelectionPath}/:code/identify-item`, element: <IdentifyItemPage /> },
  { path: `${networkSelectionPath}/:code/identify-substance`, element: <IdentifySubstancePage /> },
  { path: `${networkSelectionPath}/:code/medical-analysis`, element: <MedicalAnalysisPage /> },
  {
    path: `${networkSelectionPath}/:code/medical-chemistry-lab`,
    element: <MedicalChemistryLabPage />,
  },
  { path: `${networkSelectionPath}/:code/biochemistry-lab`, element: <BiochemistryLabPage /> },
  {
    path: `${networkSelectionPath}/:code/technical-workbench`,
    element: <TechnicalWorkbenchPage />,
  },
  { path: `${networkSelectionPath}/:code/${myProductsPath}`, element: <MyProductsPage /> },
  { path: `${networkSelectionPath}/:code/computer`, element: <ComputerPage /> },
  { path: `${networkSelectionPath}/:code/remote-hacking`, element: <RemoteHackingPage /> },
  { path: aboutPath, element: <AboutPage /> },
];

/** The pages of a signed-in character share one screen, whose frame changes them itself (SPEC-58). */
function screenOf(pathname: string): string {
  return signedInPages.some(({ path }) => matchPath(path, pathname) !== null)
    ? 'signedIn'
    : pathname;
}

function networkOf(pathname: string): string {
  return matchPath(`${networkSelectionPath}/:code/*`, pathname)?.params.code ?? '';
}

export function AppRouter() {
  const lastNetworks = useRef<readonly DeviceNetwork[]>([]);
  return (
    <LastNetworksContext value={lastNetworks}>
      <ScreenStage screenOf={screenOf} placeOf={networkOf}>
        {(location) => <AppRoutes location={location} />}
      </ScreenStage>
    </LastNetworksContext>
  );
}

function AppRoutes({ location }: { readonly location: Location }) {
  return (
    <Routes location={location}>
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
      <Route path={deviceRegistrationPath} element={<DeviceRegistrationPage />} />
      <Route path={networkSelectionPath} element={<NetworkSelectionPage />} />
      <Route path={`${networkSelectionPath}/:code/sign-in`} element={<NetworkSignInPage />} />
      <Route
        path={`${networkSelectionPath}/:code/create-credentials`}
        element={<CreateCredentialsPage />}
      />
      <Route
        path={`${networkSelectionPath}/:code/hacking-access`}
        element={<HackingAccessPage />}
      />
      <Route element={<SignedInFrame />}>
        {signedInPages.map(({ path, element }) => (
          <Route key={path} path={path} element={element} />
        ))}
      </Route>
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
