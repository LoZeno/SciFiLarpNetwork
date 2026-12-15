import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it } from 'vitest';
import { AppRouter } from '../../src/app/AppRouter';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import { NetworkBackground } from '../../src/themes/NetworkBackground';

function renderTestPage() {
  return render(
    <LocaleProvider>
      <MemoryRouter initialEntries={['/theme-backgrounds-test']}>
        <AppRouter />
      </MemoryRouter>
    </LocaleProvider>,
  );
}

describe('network background', () => {
  afterEach(cleanup);

  it('shows the theme background when the network has no uploaded image', () => {
    render(<NetworkBackground theme="green" />);

    expect(screen.getByTestId('network-background').style.backgroundImage).toMatch(/green\.svg/);
  });

  it('shows the uploaded image when the network has one', () => {
    render(<NetworkBackground theme="green" imageUrl="/api/v1/network-images/7" />);

    expect(screen.getByTestId('network-background').style.backgroundImage).toBe(
      'url("/api/v1/network-images/7")',
    );
  });

  it('gives its content the theme through data-theme', () => {
    render(<NetworkBackground theme="purple" />);

    expect(screen.getByTestId('network-background').dataset.theme).toBe('purple');
  });

  it('gives an unknown theme name the Blue theme', () => {
    render(<NetworkBackground theme="unknown" />);

    expect(screen.getByTestId('network-background').dataset.theme).toBe('blue');
  });

  it('sets no colours inline', () => {
    render(<NetworkBackground theme="purple" />);

    expect(screen.getByTestId('network-background').getAttribute('style')).not.toMatch(/--|color/);
  });
});

describe('theme backgrounds test page', () => {
  afterEach(cleanup);

  it('starts with the Blue background', async () => {
    renderTestPage();

    expect((await screen.findByTestId('network-background')).style.backgroundImage).toMatch(
      /blue\.svg/,
    );
  });

  it('switches to the chosen theme', async () => {
    renderTestPage();
    fireEvent.change(await screen.findByRole('combobox', { name: 'Theme' }), {
      target: { value: 'yellow' },
    });

    expect(screen.getByTestId('network-background').style.backgroundImage).toMatch(/yellow\.svg/);
  });

  it('shows the sample as the main button, so it keeps the theme colour on hover and press', async () => {
    renderTestPage();

    expect((await screen.findByRole('button')).classList.contains('button-primary')).toBe(true);
  });
});
