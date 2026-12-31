# Web feature: Changing news on a breached network

> **Rewritten on 2026-12-26 (Phase G grooming, approved by the user)** with the breach rules of [SPEC-68](../../SPEC-68-network-breach.md), the mark for game masters and the way to put a story back.

**Legacy route:** `Hacking\HackedNews.aspx`.

## Observed behavior

Displays active stories for the breached account's network, allows previous/next navigation, and offers an edit action protected by the shared hacking challenge. Successful challenge opens an editor populated with the selected story; submit updates title/body while preserving author, network, dates, and difficulty. A reload action returns to the first story.

## Dependencies

- The breach of SPEC-68 and the challenge of [CROSSCUT-03](../../CROSSCUT-03-server-authoritative-hacking-challenges.md) and [SPEC-64](../../SPEC-64-hacking-challenge-screen.md).
- News ([MANAGER-05](../manager-tabs/MANAGER-05-news.md)) and the feed ([WEBFORM-36](WEBFORM-36-news-feed.md)).

## Decisions

### Reading

- The breached network's page offers **News**: the stories active now on that network, as the feed shows them, with no challenge. The display author is shown too, the one exception to the SPEC-68 rule on names, but never the author's identifier or running number. Reading marks nothing as read, for anyone.

### Changing a story

- **Change story** (Italian: **Modifica notizia**) on an open story starts a challenge at the story's hacking difficulty, which is 1 or more. No plug is accepted. The story is its own cooldown target.
- A success opens the editor and lets the hacker change that story until the breach ends.
- The hacker changes the title and the body only, by the MANAGER-05 rules. The author, network, times and difficulty stay.
- The body follows the player rule for media: pictures and videos already in the story may stay or go, and new ones are refused with `errors.playerMediaNotAllowed`.
- A story changed by someone else since it was read is refused with `errors.changedOnAnotherDevice` and keeps the typed text. A story that has ended can no longer be changed.
- A save carries a client request id, by the rules of the [event-sourced domain](../../../architecture/event-sourced-domain.md) document.

### What readers see

- The changed story, with no sign that it was changed, under its author's name. Like any edit, it makes the story unread again.

### For game masters

- The Management News screen marks the story **Changed by a hacker** (Italian: **Modificata da un hacker**) and shows who changed it, when, and the text before the first of the hackers' changes.
- Administrators get **Put the text back** (Italian: **Ripristina il testo**), which saves that earlier title and body as a new edit and clears the mark. An administrator's edit clears it only when it changes the title or the body; one that changes only other fields, such as the end time, keeps the mark and the earlier text.
- While the mark is there, the pictures and videos of the earlier text count as in use, so they cannot be removed from the media library and the text can always be put back.
- The change is in the Hacking log, and counts for tracking ([SPEC-70](../../SPEC-70-breach-alerts-and-tracking.md)).

## Decided when it was built

- The stories open one at a time on a page of their own, with **Previous**, **Next** and **Back to news**. The open story is in the page's address, so a browser reload and the Back button keep it.
- A won challenge unlocks the story at the difficulty that was beaten. It locks again only when a game master raises the difficulty above that; the typed text then stays in the form, but cannot be saved.
- The title is saved trimmed, as MANAGER-05 says. A save that changes neither title nor body succeeds and records nothing.
- After `errors.changedOnAnotherDevice`, only **Reload** replaces the typed text. **Change story** reads the story again first, so the hacker starts from the latest text.
- Hackers get no live updates. The list is read again when a story starts or ends. A story that ends while it is open can still be read, but no longer changed.
- **Last saved by** names whoever saved last: the hacker, or an administrator who has since changed only other fields, such as the end time. The mark stays in both cases. Each hacker is listed once, with the time of their last change, the latest first.
- **Put the text back** is refused with `errors.concurrentChange` when the story has changed since it was shown, or has no mark. The Management app then says that the story changed meanwhile, and shows the list and the story as they are now.
- An administrator's edit that meets a hacker's change is refused once, and the dialog says that a hacker changed the text. When the administrator typed no other title or text, the hacker's text is taken into the dialog, so saving a new end time keeps it and its mark. Otherwise the typed text is kept, and saving again replaces the hacker's.
- The Hacking log names a story by its headline, and by both headlines when the title changed.

## Acceptance criteria

- Only active stories of the breached network are listed. No stories, one story, first and last are clear. The breach's media route (SPEC-68) serves a picture of an active story of that network and refuses one of an ended story or of another network's, each with an API test.
- A story can be saved only after its own won challenge, in the same breach. Another story needs another challenge. Each has an API test.
- A client cannot change the author, network, times or difficulty.
- Neither the feed, the story nor the notice tells players that a story was changed, with an API test. Only a tracking finding (SPEC-70) does.
- Two hackers, or a hacker and a game master, who save at the same moment never overwrite each other unseen.
- **Put the text back** brings back the title and body from before the first hacker's change after two changes, with a test. Readers see the mark and cannot use it.
- An administrator's edit of only the end time keeps the mark and **Put the text back**; one of the body clears them. Each has a test.
- A picture that a hacker took out of a story cannot be removed from the library while the mark is there, and **Put the text back** brings it back. Once the mark is cleared, a picture nothing uses can be removed.
- Every story changed by a hacker, and every one put back, is in the Hacking log.
- The text is shown safely, as content Markdown, everywhere.
- All labels and messages are in English and Italian.

## Verification

- Integration and API tests cover the rules above.
- Web client tests cover the list, the challenge, the editor, its refusals, and English and Italian; Management-client tests cover the mark, the earlier text and putting it back. Storybook gets stories for the breached news and its editor ([SPEC-52](../../SPEC-52-storybook.md)).
