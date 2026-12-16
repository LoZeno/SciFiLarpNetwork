/**
 * A browser sends no focus events to a window that does not have the focus, and Playwright always pretends its
 * window has it. Dropping the browser's own focus events shows the stories what such a window shows them.
 */
for (const type of ['focus', 'focusin', 'blur', 'focusout']) {
  window.addEventListener(
    type,
    (event) => {
      if (event.isTrusted) {
        event.stopImmediatePropagation();
      }
    },
    { capture: true },
  );
}
