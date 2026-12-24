# SPEC-61: New message notice in the top bar

## Purpose and scope

A player who is busy on another page, such as Storage or Contacts, does not see that a message has arrived. This specification adds a small notice to the top bar of the web client (`Frontend`): “1 new message received”, “2 new messages received”, and so on, on every page after sign-in.

Requested by the user on 2026-12-23, after the hand test of [WEBFORM-33](legacy-features/webforms/WEBFORM-33-messages.md). The user placed it right after the news feed ([WEBFORM-36](legacy-features/webforms/WEBFORM-36-news-feed.md)). The Management application does not change.

## Dependencies and changed specifications

- [WEBFORM-33](legacy-features/webforms/WEBFORM-33-messages.md): the mailbox, the unread count and the player live-update connection. This specification adds one bare signal to that connection.
- [SPEC-58](SPEC-58-web-client-layout-and-navigation.md): the top bar, the page frame that stays in place across page changes, and the rules for animations and reduced motion.
- [SPEC-53](SPEC-53-player-hud-look.md): the look of the notice.
- [WEBFORM-38](legacy-features/webforms/WEBFORM-38-character-home.md): the Home tile with the unread count, which keeps working as it does.
- [SPEC-52](SPEC-52-storybook.md) and [SPEC-54](SPEC-54-storybook-in-a-real-browser.md): stories and their run in a real browser.

## Product model

Decided with the user on 2026-12-23.

### What it shows

- The notice is a small rectangular panel with the text and a close button (**×**) to the right of it.
- The text is “1 new message received” (Italian “1 nuovo messaggio ricevuto”) or “{0} new messages received” (Italian “{0} nuovi messaggi ricevuti”). The close button is named “Close notice” (Italian “Chiudi avviso”) for screen readers.
- Clicking the notice does nothing: the player opens Messages from the **Navigation** pane.
- It shows on every page of a signed-in character whose inbox is open on the network, Messages included, so new messages are seen there too. A character without an open inbox never sees it.

### Counting

- The client counts the messages that arrive in the character's inbox. The server never sends a number: each arrival is one bare signal, and the client adds one for each.
- **One new signal.** The live connection of WEBFORM-33 gains a bare “message arrived” signal, sent to an inbox once for each message delivered to it. It carries nothing, like the other signals. The existing “inbox changed” signal stays as it is, because it also fires when the player reads, hides or sends a message, which are not arrivals.
- The first arrival opens the notice with 1. Each later arrival adds one while the notice is open.
- The count lives in the page frame, so it survives page changes. It is lost on a browser reload, on sign-out and when the session ends; it is never kept in browser storage.
- Signals sent while the connection was down are lost, so the count may be lower than the real number. The unread count on Home and in Messages stays the exact figure.

### Closing and starting again

- **×** closes the notice and sets the count back to 0, so the next arrival opens it again with 1.
- The notice also closes, and the count goes back to 0, once the player has read the messages: when the inbox has no unread message any more. The client checks the unread count when the notice opens, after each signal, and after each reconnect.
- It never closes by itself after a time, unlike the green notices of SPEC-58, because the player may be away from the screen.

### Where it sits

- **Wide screen:** inside the top bar, in the middle of the free space between the network name and the clock.
- **Phone:** under the top bar, centred, because the bar has no room. It pushes nothing down: it floats over the page's top edge, and the page keeps a margin so it never covers a heading.
- It expands from its centre when it opens and shrinks back when it closes, in about 0.25 s, by `transform` and `clip-path` only (SPEC-58). When the count changes, the number changes in place. With reduced motion on, it appears and goes at once.
- It is announced politely to screen readers (`role="status"`), once on opening and once for each new count. Its close button is in the tab order after the bar's other controls.

### One connection per device

- Today the Messages page and the Home tile each open their own live connection. The page frame now holds the one connection for the signed-in session, and Messages and the Home tile listen to it.
- When the connection closes, the frame checks the session as WEBFORM-33 says: an ended session shows the ended-session screen, and a valid one reconnects.

## Acceptance criteria

- A message arriving while the player is on any page of a signed-in character opens the notice with “1 new message received”, in English and Italian.
- Each further arrival adds one; reading, hiding or sending a message does not.
- **×** closes it, and the next arrival shows 1 again.
- Reading every unread message closes it and sets the count to 0.
- It stays across page changes, Messages included, and is gone after a browser reload and after sign-out.
- On a wide screen it is inside the top bar between the name and the clock; on a phone it is under the bar and covers no heading.
- A character without an open inbox never sees it.
- The signal carries no message, sender or recipient data, and only the receiving inbox gets it, with an API test.
- One live connection is open per signed-in device, shared by the frame, Messages and the Home tile.
- With reduced motion on, nothing moves and the notice still works.

## Verification

- Backend integration tests: one “message arrived” signal per delivered inbox, none for the sender or for reads and hides.
- Web client tests: opening, counting, closing by **×**, starting again at 1, closing when everything is read, surviving page changes, the reset on reload and sign-out, the phone and wide placements, and a single connection.
- Storybook stories for one and several new messages, on a wide screen and a phone, in both languages, run in the browser test.
- The user checks the look by hand, on a computer and on a phone, before the row is marked done.
- The wiki pages for the web app and Messages show the notice in English and Italian.
