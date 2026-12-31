# SPEC-61: New message and news notice in the top bar

> **Changed on 2026-12-26 (Phase G grooming):** [SPEC-70](SPEC-70-breach-alerts-and-tracking.md) adds breach alerts, first in the notice, before news and messages. Unlike the counts, the server remembers which alerts were closed. Built with SPEC-70 on 2026-12-31.

## Purpose and scope

A player who is busy on another page, such as Storage or Contacts, does not see that a message or a news story has come in. This specification adds a small notice to the top bar of the web client (`Frontend`): “2 new unread news; 1 new unread message”, on every page after sign-in.

Requested by the user on 2026-12-23, after the hand test of [WEBFORM-33](legacy-features/webforms/WEBFORM-33-messages.md), and extended to news on 2026-12-24, while row 74 was being built. The user placed it right after the news feed ([WEBFORM-36](legacy-features/webforms/WEBFORM-36-news-feed.md)). The Management application does not change.

## Dependencies and changed specifications

- [WEBFORM-33](legacy-features/webforms/WEBFORM-33-messages.md): the mailbox and the player live-update connection.
- [WEBFORM-36](legacy-features/webforms/WEBFORM-36-news-feed.md): the news feed, scheduled stories, and edits that make a story unread again.
- [SPEC-58](SPEC-58-web-client-layout-and-navigation.md): the top bar, the page frame that stays in place across page changes, and the rules for animations and reduced motion.
- [SPEC-53](SPEC-53-player-hud-look.md): the look of the notice.
- [WEBFORM-38](legacy-features/webforms/WEBFORM-38-character-home.md): the Home tiles with the unread counts, which keep working as they do.
- [SPEC-52](SPEC-52-storybook.md) and [SPEC-54](SPEC-54-storybook-in-a-real-browser.md): stories and their run in a real browser.

## Product model

Decided with the user on 2026-12-23 and 2026-12-24.

### What it shows

- The notice is a small rectangular panel with the text and a close button (**×**) to the right of it.
- The text has a half for news and a half for messages, in that order, joined by “; ”. A half with nothing new is left out, and with neither the notice is not shown.

  | Count | English | Italian |
  | ----- | ------- | ------- |
  | One story | 1 new unread news | 1 nuova notizia non letta |
  | More stories | {0} new unread news | {0} nuove notizie non lette |
  | One message | 1 new unread message | 1 nuovo messaggio non letto |
  | More messages | {0} new unread messages | {0} nuovi messaggi non letti |

- The word “new” tells the player that the number is not the total of unread messages or stories, but only of those that came in.
- The close button is named “Close notice” (Italian “Chiudi avviso”) for screen readers.
- Clicking the notice does nothing: the player opens Messages or News from the **Navigation** pane.
- It shows on every page of a signed-in character, Messages and News included. A character without an open inbox gets only the news half.

### Counting

- Each number counts what came in since the player signed in, reloaded the page or last pressed **×**, **and is still unread**. So it goes down as the player reads, on this device or another, and never counts what was already unread before.
- **Messages.** A received message counts until it is read or hidden. When the inbox is closed, its half goes away.
- **News.** A story counts from the moment it shows in the feed, so a scheduled story counts at its start and not when it is written. It stops counting when it is read, ends, or moves to another network.
- **Edited stories.** An edit makes a story unread again, so it counts as new. A story edited more than once before it is read counts once.
- The counts live in the page frame, so they survive page changes. They are lost on a browser reload, on sign-out and when the session ends, and are never kept in browser storage.

### Closing and starting again

- **×** closes the notice and starts both counts again at 0. What was counted then is not counted again, except a story edited afterwards, even if it was still unread.
- Each half goes away once its new items are read, and the notice closes when both are gone.
- It never closes by itself after a time, unlike the green notices of SPEC-58, because the player may be away from the screen.

### How the client counts

- No new signal is needed. The server's bare “inbox changed” and “feed changed” signals already fire for every arrival, read, hide and edit; a signal for arrivals alone could never lower the count.
- After each signal and each reconnect, the client reads the feed and the newest inbox messages through the normal authorized queries, and compares them with the ones it had first read, or had when **×** was pressed. So nothing that came in while the connection was down is missed.
- The inbox is read page by page until it reaches a message that is not new, so the number is right beyond one page of 20.
- A read that fails keeps the last numbers and is tried again after 30 seconds.
- The server sends one signal of each kind whenever a connection opens or comes back, and the client relies on them to catch up, without a second round of its own.
- When an “inbox changed” signal reaches a character without an inbox, the client reads the session again, because an administrator may have just opened one. What that inbox holds when the client first reads it is not counted, because a reopened inbox can hold old messages.

### Where it sits

- **Wide screen (over 1200 px):** inside the top bar, in the free space between the network name and the clock. With a very long network name the bar breaks into two rows, and the notice takes the second.
- **Narrower, and phones:** under the top bar, centred, because the bar has no room. It pushes nothing down: it floats over the page's top edge, and pages and panels in front keep a margin so it never covers a heading. On a phone its text takes two lines.
- It expands from its centre when it opens and shrinks back when it closes, in about 0.25 s, by `transform` and `clip-path` only (SPEC-58). When a count changes, the text changes in place. With reduced motion on, it appears and goes at once.
- It is announced politely to screen readers (`role="status"`), once on opening and once for each new text. Its close button is in the tab order after the bar's other controls.

### One connection per device

- Before, the Messages page, the News page and the Home tiles each opened their own live connection. The page frame now holds the one connection for the signed-in session, and all of them listen to it.
- The character session carries its own live-updates link, because a character without an inbox needs the connection too.
- When the connection closes, the frame checks the session as WEBFORM-33 says: an ended session shows the ended-session screen, and a valid one reconnects.

## Acceptance criteria

- A message or a story that comes in while the player is on any page of a signed-in character opens the notice with the texts above, in English and Italian.
- What was unread before sign-in is never counted.
- Reading or hiding a new message, and reading a new story, lowers the count; the notice closes when nothing new is unread.
- An edited story counts, once however often it was edited; a scheduled story counts when it starts; an ended one stops counting.
- **×** closes the notice, and the next arrival shows 1 again.
- It stays across page changes, Messages and News included, and is gone after a browser reload and after sign-out.
- On a wide screen it is inside the top bar between the name and the clock; on a narrower one it is under the bar and covers no heading.
- A character without an open inbox is told about news only.
- One live connection is open per signed-in device, shared by the frame, Messages, News and the Home tiles.
- With reduced motion on, nothing moves and the notice still works.

## Verification

- Backend integration test: the character session links to the live updates.
- Web client tests: both texts for one and several, each half alone, more than one inbox page, counts that go down, edited, scheduled and ended stories, **×** and starting again, a character without an inbox, page changes, reload, a lost connection, a failed read, a single connection, and reduced motion.
- Storybook stories for one and several of each kind, each kind alone, a long network name and the closed notice, in both languages, run in the browser test.
- The user checks the look by hand, on a computer and on a phone, before the row is marked done.
- The wiki pages for the web app, Messages and News show the notice in English and Italian.
