# Web feature: Network news feed

**Legacy route:** `Notizie\Notizie.aspx`.

## Observed behavior

Loads active news for the current network and current time, then displays stories sequentially with previous/next navigation, author/date/title/body, and a randomly selected reporter image.

## Decisions

Approved with the user on 2026-12-18, during the backlog grooming before Phase F. The user approved the changes made during its review on 2026-12-18 and 2026-12-19.

- The feed is a list of headlines, newest start first. Tapping one opens the full story, with **Previous** and **Next** inside it.
- It shows the stories active now on the signed-in network, using the active-stories query of [MANAGER-05](../manager-tabs/MANAGER-05-news.md). The server decides the network and the time.
- A story shows its title, author, start time, and body drawn from the server-parsed content of [WEBFORM-34](WEBFORM-34-contacts.md), with its pictures and videos.
- An open story starts with one line: “Reported by: {author}” in bold on the left (“Riportato da:” in Italian) and “Sent on: {start time}” on the right (“Inviato il:”). A dividing line separates it from the body (decided by the user on 2026-12-24).
- The feed shows each story's display author: the author character's name, or the story's byline when it has one ([SPEC-56](../../SPEC-56-planting-fake-news.md), Phase G). The story read model carries the display author, so planted stories need no feed change. [SPEC-71](../../SPEC-71-flagging-fake-news.md) adds **Flag as fake** and the mark **Flagged as fake** (2026-12-26).
- The legacy random reporter picture is dropped; stories carry their own pictures.
- New stories appear without reloading, by the player live-update contract of [WEBFORM-33](WEBFORM-33-messages.md): the signal is “feed changed” for the signed-in network, and the feed is reloaded once after every reconnect.
  - Every saved story change that can alter the active stories or the next start or end on a network sends it, also for a story that has not started yet; a story moved to another network signals both.
  - A scheduled story becomes visible, and an ended one disappears, at its time with no write, so the feed response carries the number of seconds, computed by the server, until the next start or end of a story on that network, and the client reloads the feed after that delay, waiting at least 5 seconds between reloads.
  - The server caps the delay at 1 hour and leaves it out when no start or end is coming, so a story scheduled weeks ahead cannot overflow a browser timer.
  - Device clocks are never used, because venue devices may not match the server.
  - The top bar also tells the player, on every page, how many stories started or were edited since sign-in and are still unread ([SPEC-61](../../SPEC-61-new-message-notice.md)).
  - The server keeps no timer, so restarts and edited story times need nothing more.
- **Previous** leads to the story above in the list (newer) and **Next** to the one below (older); stories that start together are ordered by their identifier.
- A feed that could not be read is read again after 30 seconds, because the wait it would have brought is unknown; the headlines last read stay in view. An open story that could not be read, or marked read, is tried again after 30 seconds too, while the feed lists it.
- A reload keeps the open story and its **Previous**/**Next** position. The open story is part of the page's address, so a browser reload opens it again. A story that ends while open stays readable with an **Ended** notice until the player closes it.
- Every signed-in character can read the feed; it needs no skill, and its tile is always on home.
- The tile shows how many stories the character has not read, as “News: 3 unread” or “News: no unread” (decided by the user on 2026-12-21, [WEBFORM-38](WEBFORM-38-character-home.md)).
  - Decided by the user on 2026-12-24: opening a story, also with **Previous** or **Next**, marks it read for that character on every device. The server keeps this. Only stories active now on the signed-in network count.
  - An edit by a game master makes the story unread again for everyone (this replaces the earlier proposal that an edited story stays read). The server therefore keeps the story version each character has read, and the client says which version it showed, so an edit the player has not seen yet stays unread.
  - A story that is edited while it is open is shown again with its new text, and only then marked read, also when another device of the character read the edit first: each headline carries its story's version.
- A story's hacking difficulty is ignored here: it guards editing in Phase G ([WEBFORM-14](WEBFORM-14-hacked-news.md)), not reading.

## Acceptance criteria

- The feed displays only stories active for the selected network and configured current time, ordered consistently and deterministically.
- The feed is a headline list, newest start first; a story opens in full with previous/next inside it, never moving outside the available range; no-news and single-story states are clear.
- Each story shows its display author (the author character's name, or its byline when it has one), start time, title, body and media, with accessible text alternatives.
- New, scheduled and ended stories appear or disappear without reloading: live updates are bare “feed changed” signals for the signed-in network only, and the client reloads after the server-computed delay to the next start or end, at least 5 seconds apart and at most 1 hour, with no reload scheduled when nothing is coming; web client tests cover a device clock ahead of and behind the server, a story scheduled beyond the browser timer limit, no upcoming change, and a story published while the connection is down, which appears after the reconnect. Another test schedules a story while a feed with nothing coming is open, and checks that it appears at its start time.
- A reload keeps the open story and its Previous/Next position; a story that ends while open stays readable with an **Ended** notice; a UI-level test reloads while a story is open.
- Refreshing does not unexpectedly reorder the feed.
- Home's news tile shows the number of unread stories, and changes without reloading when a story starts, ends, is read or is edited.
- A story read on one device is read on the character's other devices, and unread again for every character after an edit.
- Story content is rendered safely and network scope is checked server-side.
