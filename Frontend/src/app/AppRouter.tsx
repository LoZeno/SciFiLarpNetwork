import { lazy, Suspense } from 'react';
import { Route, Routes } from 'react-router-dom';
import { DeviceGate } from '../device/DeviceGate';
import { DeviceRegistrationPage } from '../device/DeviceRegistrationPage';
import { deviceRegistrationPath } from '../device/deviceApi';
import { App } from './App';

const QrCaptureTestPage = lazy(() =>
  import('../scanning/QrCaptureTestPage').then((module) => ({
    default: module.QrCaptureTestPage,
  })),
);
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
        path="/qr-capture-test"
        element={
          <Suspense fallback={null}>
            <QrCaptureTestPage />
          </Suspense>
        }
      />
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
      <Route
        path="*"
        element={
          <DeviceGate>
            <App />
          </DeviceGate>
        }
      />
    </Routes>
  );
}
