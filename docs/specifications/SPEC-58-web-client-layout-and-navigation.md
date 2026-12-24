# SPEC-58: Web client layout and navigation

## Purpose and scope

The player pages have the HUD look of [SPEC-53](SPEC-53-player-hud-look.md), but they feel like static pages. This specification makes the web client (`Frontend`) feel alive:

- a **Navigation** pane on every page after sign-in;
- panels that collapse and beam out like an old CRT television when the player changes page;
- panels that open in front of others, with everything behind them dimmed;
- a few small animations in the shared HUD parts.

Requested by the user on 2026-12-20. Only the web client changes; the backend, the API and the Management application do not.

## Dependencies and changed specifications

- [SPEC-53](SPEC-53-player-hud-look.md): the look of every player page. This specification replaces its rule against slide and drop animations; its other rules stay.
- [WEBFORM-38](legacy-features/webforms/WEBFORM-38-character-home.md): the character home, and the features the server offers. The pane replaces its **Home** button in the bar.
- [WEBFORM-34](legacy-features/webforms/WEBFORM-34-contacts.md): the first page to use panels in front of others.
- [WEBFORM-26](legacy-features/webforms/WEBFORM-26-end-session.md): signing out hides the page's content at once.
- [SPEC-52](SPEC-52-storybook.md) and [SPEC-54](SPEC-54-storybook-in-a-real-browser.md): the stories of every screen, and their run in a real browser.

## Product model

Approved with the user on 2026-12-21, after an interactive mock-up; the last details were confirmed the same day.

### Page frame

- The top bar is always present after sign-in, and **Sign out** stays in it.
- The bar, the network's background and the **Navigation** button stay in place while the player changes page. Only the panels change.
- The character's session is still read again on every page change, so the pane always shows what the server allows now. The bar and the pane stay on screen during that read.
- The bar shows a clock and the real state of the connection to the server:
  - the clock shows the device's time, in hours and minutes, and is hidden on phones to save room;
  - the connection shows **Connected** (Italian **Connesso**) or **No connection** (Italian **Nessuna connessione**), each with an icon, so colour is never the only sign;
  - it changes to **No connection** when a request gets no answer or the browser reports that it is offline, and back when the server answers. While the page is visible, the client asks the API root every 30 seconds, and every 10 seconds while there is no connection. No answer within 8 seconds counts as no connection. An error answer from the API still counts as connected; an error page from the proxy in front of it, which answers while the server is down, does not.

### Navigation pane

- It is on every page while a character is signed in, and on no page before sign-in.
- The About page ([WEBFORM-37](legacy-features/webforms/WEBFORM-37-about.md)) follows the same rule. Opened from a page of a signed-in character, it has the top bar with **Sign out**, the pane, and the network's look, and it changes like any other page. Opened directly, or from a screen before sign-in, it keeps the plain blue frame without the pane, and its **Back** goes to network selection when there is no screen to go back to. It then never asks for the device's session: that may belong to the previous player, who did not sign out, and a screen before sign-in must not lead the next player into that character ([WEBFORM-38](legacy-features/webforms/WEBFORM-38-character-home.md)). It never needs a sign-in, and a session that has ended never sends it to the sign-in screen. After a sign-out that failed it opens too, in the plain frame.
- Closed, it is a button in the bottom-left corner with only the word **Navigation** (Italian **Navigazione**).
- Open, it rolls up from the button into a panel with one button per area, one under the other: **Home** first, then the features the server links on the session, in the server's order. The server already works these out from skills, game flags and game settings (WEBFORM-38, [SPEC-55](SPEC-55-game-settings.md)). The current page is marked.
- The panel is as see-through as the other panels (75% opaque); its buttons are opaque.

| Input | Opens | Closes |
|---|---|---|
| Mouse | Pointing at the button for 0.1 s | Leaving the button and the panel for 0.3 s |
| Touch | Tapping the button | Tapping the button again, or anywhere outside |
| Keyboard | Enter or Space on the button | Escape, or moving the focus out of the pane |

- Choosing an area closes the pane and changes the page. Choosing the current page only closes the pane.
- About 15 areas are planned by the end of Phase F. The panel never grows over the top bar; a longer list scrolls inside it.
- Every page leaves enough room at its end that the button never covers its last content.
- Home keeps its tiles, so new players see their areas at once. Later a tile also tells its area's news, such as “News: 3 unread” ([WEBFORM-38](legacy-features/webforms/WEBFORM-38-character-home.md)).
- **Home** in the pane replaces the **Home** button that WEBFORM-38 planned for the bar, and the **Back** link of Contacts.

### Panels in front, and dimming

- A page can open a panel in front of another. The first is the contact list: choosing a contact opens its details in a panel in front of the list, and the list stays in place behind it.
- Everything behind the front panel is dimmed by a dark sheet in the backdrop colour, 68% opaque. Panels are never faded, because a faded panel would let the bright background show through.
- **Nothing is dimmed twice.** When the pane opens over a page with a panel in front, only that panel gets darker; what is already dimmed stays as it is.
- A panel in front does not dim the top bar or the **Navigation** button. The open pane dims everything except itself and its button, the top bar included. The bar keeps working while dimmed.
- While a panel is in front, what is behind it cannot be focused or used. Clicking or tapping the dimmed part, or pressing Escape, closes the front panel. Escape closes only the frontmost thing, so an open pane closes first, and a tap that closes the pane does nothing else: what is under the finger does not react, except the top bar. A mouse click may go through, because the pane closes by itself when the mouse leaves it. A press that starts inside the panel and ends beside it, as when selecting text, closes nothing.
- Opening a panel moves the focus into it. Closing it returns the focus to what opened it.

### Lists

Decided by the user on 2026-12-21 for Contacts; later pages that are one list follow it too.

- The panel always ends just above the **Navigation** button, however short the list.
- Action buttons, such as **Add contact**, are at the bottom of the panel and always in view. Only the list scrolls. On a very low screen the list keeps some height, and the page scrolls too.
- A new search shows its results from the top.

### Contacts

- **List.** Each contact takes two lines: the name in bold with the address beside it in normal weight, then the first line of the notes. A name, address or note too long for its line is cut with “…”; the details show it whole.
- **Size.** On a wide screen the front panel is at the right edge, up to about 920 px wide, so the free room on the right is used and the list shows on the left (changed by the user on 2026-12-21). A question sits in the middle of the panel it is about. On a phone it has the full width, under the top bar. A long contact or form scrolls inside it.
- **Details.** Choosing a contact shows its details with **Edit**, **Remove** and **Close**.
- **Edit.** No third panel opens: the panel with the details expands into the form. Its edges grow from the size of the details to the size of the form in about 0.25 s, while the form fades in. **Save** and **Cancel** shrink it back to the details the same way. While the form saves, and until the saved contact has been read again, the pulsing line shows beside its buttons. **Cancel** shows the details at once; only after a save that failed, which may have reached the server, does it read the contact again first.
- **Add.** **Add contact** opens the form in a front panel, like a contact.
- **Questions.** The removal question and the unsaved text question show in a small panel in front, which dims the contact or the form. When a removal is refused because the contact changed on another device, closing that message by Escape or a click beside it reads the contact again, as **Reload** does.
- **After saving.** A new or edited contact shows its details. After a removal the front panel closes, and the list says that the contact was removed.

### Notices of what the player did

Decided by the user on 2026-12-23, after the hand test of [WEBFORM-33](legacy-features/webforms/WEBFORM-33-messages.md).

- A green notice that says what the player has just done, such as “The contact was removed.”, “Your message was sent.” or “A copy was saved at the top of your Storage.”, closes by itself after 6 seconds. Contacts, Storage and Messages use one shared component for it.
- On Messages it also closes when the player opens the other view, another page or a message, and it does not come back when the player returns.
- Error notices stay until the player acts, because they say what to do next.

### Page changes

- On every change between two pages of the signed-in character, by the pane, a Home tile, a link, or the browser's Back and Forward:
  1. the panels collapse into a bright horizontal line, and the line shrinks to nothing;
  2. a line grows for the new page, and its panels beam out from it.
- A whole change takes about 0.6 s: 170 ms, 100 ms, 100 ms and 200 ms in the mock-up. The new page loads while the old one collapses, so the animation does not add to the loading time.
- **The line is the loading sign.** When the new page is not ready, the line stays short and pulses until it is, with “Loading” for screen readers. A failed load beams out its error panel. The first page after sign-in or a browser reload starts with the pulsing line.
- Panels in front use the same effect, faster: about 0.2 s to open or close.
- A second choice during a change wins: the client ends on the last page chosen and never shows the one between. A page that finishes loading does not take the focus from the open pane, so the player can go on choosing. Collapsing panels take no clicks. A page, panel or sign-in screen the player returns to while it still collapses opens afresh, without what was typed in it.
- After a change the focus goes to the new page's heading.
- Signing out, an ended session and a device that is no longer registered hide the content at once, with no collapse, so nothing of the character stays on screen (WEBFORM-26).

### Screens before sign-in

Asked for by the user on 2026-12-21, because the change from network selection to a still sign-in screen was jarring.

- Network selection, sign-in, creating credentials, device registration and About without a character use the same effect: their panels collapse, and the panels of the next screen beam out. So does the change from sign-in to the character's first page. The next screen loads while the old one collapses, with the same pulsing line.
- Each of these screens has its own bar and background, which change with it once the panels have collapsed. When the network changes, the new background lights up in 0.5 s. Between two screens of one network it stays as it is, and the network's look stays while the next screen loads.
- Choosing **Scan access card**, **Type access code** or **Use username and password** unrolls the scanner or the fields downwards from their button in 0.25 s, and what is below moves along. The part that was open shrinks back into its button at the same time, because only one is open at a time ([SPEC-43](SPEC-43-network-sign-in.md)). Scanning on the create credentials screen, and the steps of device registration, unroll the same way.

### Text that is not saved

- When a form holds typed text that is not saved, everything that would lose it asks first: the pane, any link, **Sign out**, closing the front panel, and the browser's Back and Forward.
- The question is “Save your changes before you leave?” (Italian “Vuoi salvare le modifiche prima di uscire?”), with **Save** (**Salva**), **Don't save** (**Non salvare**) and **Stay** (**Resta**).
  - **Save** saves as the form's own button does, then goes on. When the save is refused or gets no answer, the player stays on the form, with its message and the typed text. Every read of the player pages, such as a page or the notes preview, every save that can learn later what it did, and sign-out, which is safe to send again, give up when its answer has not started after 15 seconds, so the question never stays locked. An answer that has started is not cut off. Sign-in, creating credentials and registering the device wait for their answer instead, because they could never learn whether the server carried them out.
  - Escape means **Stay**.
  - Leaving while the form is already saving does not ask: the client waits for that save, then goes on. When the save is refused or gets no answer, the player stays on the form.
  - The bar still works while the question is open. When the player chooses another way out there, such as **Sign out**, the answer is for the last one chosen.
- The form's own **Cancel** does not ask: it already means “don't save”.
- A form whose values are back to what they were does not ask.
- Closing or reloading the browser tab shows the browser's own warning; browsers do not allow our text there.
- An ended session cannot ask, because nothing can be saved any more.
- Unsent messages survive a page change ([WEBFORM-33](legacy-features/webforms/WEBFORM-33-messages.md)), so changing page never asks about them.

### Small animations

They belong to the shared HUD parts, so every player page gets them, pages before sign-in included.

| Animation | Rule |
|---|---|
| List rows arrive one by one | 30 ms apart, for the first 10 rows; the rest come with the tenth. Only when a list opens, never while searching. |
| Panel titles type themselves in | 0.3 s in all, however long the title is. The title keeps its full width from the start, and screen readers get the whole title at once. |
| Light sweeps across a button | Once, on hover, or on press for touch. Disabled buttons have none. |
| Small light runs along the tick line under the bar | One slow pass about every 8 s. It stops while the page is hidden. |

- Text that decodes from scrambled signs is kept for hacking, such as decrypting an encrypted datapad file. It is not built in this row: [SPEC-37](SPEC-37-datapad-hacking.md) builds it.
- There are no flickers or scan lines over a page, because they make text hard to read, and no sounds, because many devices share one room.

### Speed and less motion

- Animations change only `transform`, `opacity` and `clip-path`, so low-cost tablets keep up. There are two exceptions: `brightness`, for the flash on a collapsing panel and for dimming the front panel and the bar, and the `height` of the one part that expands or shrinks. Apart from the tick light and the pulsing line, nothing moves without the player doing something.
- With the device's reduced-motion setting on, nothing moves: pages, panels and the pane change at once, titles and rows are there at once, there is no sweep and no tick light, and the loading line stands still beside the word “Loading”. Dimming stays, without a fade.
- Nothing depends on an animation finishing: when the browser cannot play one, the change happens at once.

## Acceptance criteria

- Every page of a signed-in character, About included, has the top bar with **Sign out**, the clock and the connection state, and the **Navigation** button; no page before sign-in has the pane. About opens without a signed-in character, without the pane.
- The bar, the background and the pane are not removed and drawn again on a page change.
- The pane lists Home and exactly the features the server offers, marks the current page, and follows a change of the character's features at the next page change.
- The pane opens and closes by mouse, touch and keyboard as in the table. With 15 areas it scrolls and never covers the top bar, on a phone and on a wide screen.
- With many contacts only the list scrolls: **Add contact** stays in view above the **Navigation** button, on a phone and on a wide screen.
- Opening a contact shows it in front of the dimmed list. Opening the pane then dims the contact, and the list gets no darker.
- **Edit** expands the details into the form, and **Save** and **Cancel** shrink it back.
- Page changes collapse and beam out as described, before sign-in as well as after it; a slow server shows the pulsing line; the last page chosen wins.
- On the sign-in screen the chosen way to sign in unrolls, and the one that was open shrinks back.
- Signing out and an ended session leave no character content on screen, not even during an animation.
- No typed text is lost without the question, except when the session ends.
- With reduced motion on, nothing moves and every page still works.
- Text on every panel, the pane included, still passes the contrast checks of SPEC-53, and the sheet's colour comes from the palette script.
- All texts are in English and Italian.

## Verification

- Web client tests cover the pane's list, its marks, mouse delays, touch and keyboard; the frame staying mounted across a page change; the order of the layers and the single dimming; focus on opening, closing and changing page; the last choice winning; a slow and a failed load; reduced motion; a browser without animation support; the connection state; the change between screens before sign-in and to the first page after it; the parts that unroll; and each way to leave a form with unsaved text, with **Save**, **Don't save**, **Stay** and a refused save.
- The stylesheet test that forbids transitions and animations in `hud.css` is replaced by one that allows only the properties above.
- Storybook has stories for the closed and open pane, 15 areas, a panel in front, the pane over a panel in front, the pulsing line, and the unsaved text question. They run in the browser test, in both languages.
- The user checks the look and the speed by hand, on a computer and on a phone or tablet, before the row is marked done.
- `react-web-client.md` describes the page frame, the layers and the animation rules. The wiki shows the new screens in English and Italian.
