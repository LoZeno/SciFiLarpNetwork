/** The open Navigation pane keeps the focus: it would close, while the player is choosing another page (SPEC-58). */
function isFocusInOpenPane(): boolean {
  return document.activeElement?.closest('.navigation-pane-open') != null;
}

/** Moves the focus without scrolling, unless the player is choosing another page. */
export function focusQuietly(element: HTMLElement): void {
  if (isFocusInOpenPane()) {
    return;
  }
  if (!element.matches('input, textarea, select, button, a')) {
    element.tabIndex = -1;
  }
  element.focus({ preventScroll: true });
}

/** Moves the focus to the heading of the panels in `box`, or to the box itself when they have none. */
export function focusHeading(box: HTMLElement): void {
  focusQuietly(box.querySelector<HTMLElement>('h1, h2') ?? box);
}

/** Moves the focus to the first text field of the panel in `box`, or else to its heading. */
export function focusPanel(box: HTMLElement): void {
  const field = box.querySelector<HTMLElement>('input, textarea');
  if (field === null) {
    focusHeading(box);
  } else {
    focusQuietly(field);
  }
}
