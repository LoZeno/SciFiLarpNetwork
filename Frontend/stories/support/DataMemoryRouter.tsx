import { createContext, useContext, useState, type ReactNode } from 'react';
import { createMemoryRouter, RouterProvider, type InitialEntry } from 'react-router-dom';

const ScreenContext = createContext<ReactNode>(null);

function Screen() {
  return useContext(ScreenContext);
}

/** A `MemoryRouter` that can hold back a navigation, as the application's own router can (SPEC-58). */
export function DataMemoryRouter({
  initialEntries,
  children,
}: {
  readonly initialEntries: InitialEntry[];
  readonly children: ReactNode;
}) {
  const [router] = useState(() =>
    createMemoryRouter([{ path: '*', element: <Screen /> }], { initialEntries }),
  );
  return (
    <ScreenContext value={children}>
      <RouterProvider router={router} />
    </ScreenContext>
  );
}
