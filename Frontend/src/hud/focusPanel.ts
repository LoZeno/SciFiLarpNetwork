function focusQuietly(element: HTMLElement): void {
  if (!element.matches('input, textarea, button, a')) {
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
