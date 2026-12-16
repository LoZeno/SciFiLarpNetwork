function activeElementOf(document: Document): Element | null {
  return document.activeElement === document.body ? null : document.activeElement;
}

function sendsEvent(target: Element, type: string, action: () => void): boolean {
  let sent = false;
  const listener = () => {
    sent = true;
  };
  target.addEventListener(type, listener, { capture: true });
  action();
  target.removeEventListener(type, listener, { capture: true });
  return sent;
}

function send(target: Element, type: 'focus' | 'blur', relatedTarget: Element | null): void {
  const bubblingType = type === 'focus' ? 'focusin' : 'focusout';
  target.dispatchEvent(new FocusEvent(type, { relatedTarget, composed: true }));
  target.dispatchEvent(
    new FocusEvent(bubblingType, { relatedTarget, bubbles: true, composed: true }),
  );
}

let installed = false;

/**
 * Makes `focus()` and `blur()` send their events when the browser does not. A browser moves the focus but sends no
 * event while its window is visible without having the focus. `userEvent` prepares a field when it hears that
 * event; without it, typed text shows in the field but React is never told. `userEvent` itself covers only a
 * hidden page, so this leaves hidden pages to it.
 */
export function sendFocusEventsWithoutWindowFocus(): void {
  if (installed) {
    return;
  }
  installed = true;
  const { focus, blur } = HTMLElement.prototype;

  HTMLElement.prototype.focus = function (options) {
    const document = this.ownerDocument;
    const previous = activeElementOf(document);
    const heard = sendsEvent(this, 'focus', () => focus.call(this, options));
    const focused = previous !== this && activeElementOf(document) === this;
    if (!focused || heard || document.visibilityState === 'hidden') {
      return;
    }
    if (previous !== null) {
      send(previous, 'blur', this);
    }
    send(this, 'focus', previous);
  };

  HTMLElement.prototype.blur = function () {
    const document = this.ownerDocument;
    const wasActive = activeElementOf(document) === this;
    const heard = sendsEvent(this, 'blur', () => blur.call(this));
    if (wasActive && !heard && document.visibilityState !== 'hidden') {
      send(this, 'blur', null);
    }
  };
}
