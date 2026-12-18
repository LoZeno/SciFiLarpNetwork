# Web feature: Network news feed

**Legacy route:** `Notizie\Notizie.aspx`.

## Observed behavior

Loads active news for the current network and current time, then displays stories sequentially with previous/next navigation, author/date/title/body, and a randomly selected reporter image.

## Decisions

Approved with the user on 2026-12-18, during the backlog grooming before Phase F.

- The feed is a list of headlines, newest start first. Tapping one opens the full story, with **Previous** and **Next** inside it.
- It shows the stories active now on the signed-in network, using the active-stories query of [MANAGER-05](../manager-tabs/MANAGER-05-news.md). The server decides the network and the time.
- A story shows its title, author, start time, and body rendered with the content Markdown renderer of [WEBFORM-34](WEBFORM-34-contacts.md), with its pictures and videos.
- The feed shows each story's display author: the author character's name, or the story's byline when it has one ([SPEC-56](../../SPEC-56-planting-fake-news.md), Phase G). The story read model carries the display author, so planted stories need no feed change.
- The legacy random reporter picture is dropped; stories carry their own pictures.
- New stories appear without reloading, by the player live-update contract of [WEBFORM-33](WEBFORM-33-messages.md): the signal is “feed changed” for the signed-in network. A scheduled story becomes visible at its start time with no write, so the server also signals at the next start or end time of a story on that network, and the client reloads the feed then.
- Every signed-in character can read the feed; it needs no skill, and its tile is always on home.
- A story's hacking difficulty is ignored here: it guards editing in Phase G ([WEBFORM-14](WEBFORM-14-hacked-news.md)), not reading.

## Acceptance criteria

- The feed displays only stories active for the selected network and configured current time, ordered consistently and deterministically.
- A user can navigate previous/next without moving outside the available story range; no-news and single-story states are clear.
- Author, publication date, title, body, and optional generic setting-specific media are shown with accessible text alternatives.
- Refreshing or paging does not unexpectedly reorder the feed; seeded randomness is not used for content identity or authorization.
- Story content is rendered safely and network scope is checked server-side.
