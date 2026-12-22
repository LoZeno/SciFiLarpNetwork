import { useId, type MouseEvent } from 'react';
import { NavLink } from 'react-router-dom';
import { HudButton } from '../hud/HudButton';
import { useLocale } from '../i18n/LocaleProvider';
import { useNavigationPane } from './useNavigationPane';

export interface NavigationArea {
  readonly title: string;
  readonly address: string;
}

function areaClass({ isActive }: { readonly isActive: boolean }): string {
  return `button ${isActive ? 'button-primary' : 'button-secondary'}`;
}

function stayOnCurrentPage(event: MouseEvent<HTMLAnchorElement>): void {
  if (event.currentTarget.getAttribute('aria-current') === 'page') {
    event.preventDefault();
  }
}

/** The button in the corner that rolls up into the list of areas the character may open (SPEC-58). */
export function NavigationPane({
  areas,
  isOpen,
  setOpen,
}: {
  readonly areas: readonly NavigationArea[];
  readonly isOpen: boolean;
  readonly setOpen: (isOpen: boolean) => void;
}) {
  const { t } = useLocale();
  const listId = useId();
  const { paneProps, pressButton, close } = useNavigationPane(isOpen, setOpen);
  return (
    <nav
      {...paneProps}
      className={isOpen ? 'navigation-pane navigation-pane-open' : 'navigation-pane'}
      aria-label={t('navigation.heading')}
    >
      <HudButton
        className="hud-frame"
        aria-expanded={isOpen}
        aria-controls={listId}
        onClick={pressButton}
      >
        {t('navigation.heading')}
      </HudButton>
      <div id={listId} className="navigation-roll" inert={!isOpen} aria-hidden={!isOpen}>
        <div className="navigation-panel hud-cut hud-frame">
          <ul className="navigation-areas">
            {areas.map(({ title, address }) => (
              <li key={address} className="hud-glow">
                <NavLink
                  end
                  className={areaClass}
                  to={address}
                  onClick={(event) => {
                    stayOnCurrentPage(event);
                    close();
                  }}
                >
                  {title}
                </NavLink>
              </li>
            ))}
          </ul>
        </div>
      </div>
    </nav>
  );
}
