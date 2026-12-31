# SPEC-71: Flagging fake news

## Purpose and scope

Hackers can plant fake stories ([SPEC-56](SPEC-56-planting-fake-news.md)). This specification lets cybersecurity characters check a story and flag it as fake for every reader.

Split from SPEC-56 with the user on 2026-12-26, during the backlog grooming before Phase G, because it is a feature for the other side of the game.

## Dependencies

- Planted stories (SPEC-56) and the feed ([WEBFORM-36](legacy-features/webforms/WEBFORM-36-news-feed.md)).
- The flags **Access Cybersecurity** and **Improves Cybersecurity** ([MANAGER-02](legacy-features/manager-tabs/MANAGER-02-skills.md)).

## Product model

Approved with the user on 2026-12-26.

- An open story in the feed offers **Flag as fake** (Italian: **Segnala come falsa**) to a character with Access Cybersecurity. It asks for confirmation and has no minigame.
- The server then checks the story. The check succeeds when the story is planted **and** the character's cybersecurity level (1 plus the skills with Improves Cybersecurity) is at least the hacker's hacking level when the story was planted.
- **Success:** the story is flagged at once. Every reader sees the mark **Flagged as fake** (Italian: **Segnalata come falsa**) on its headline and in the story.
  - The mark names neither the hacker nor the character who flagged it.
  - The story stays online until its end, and is not made unread again.
  - Nobody can take the mark away but a game master.
- **Otherwise:** the character reads “No proof found.” (Italian “Nessuna prova trovata.”) and nobody else sees anything. The answer is the same for a real story, for a real story changed by a hacker ([WEBFORM-14](legacy-features/webforms/WEBFORM-14-hacked-news.md)), and for a planted story by a stronger hacker. So a wrong check costs nothing and tells nothing false.
- The check can be repeated. It gives the same answer until the character's level grows.

### For game masters

- The Management News screen shows **Flagged as fake** with who flagged it and when. Administrators can remove the flag.
- Every check, with its result, is in the Hacking log ([SPEC-65](SPEC-65-hacking-log.md)).

## Decided when it was built

- A check of a story that is already flagged, such as two at the same moment, answers by the same rule and is in the Hacking log, but adds no second flag. **Flag as fake** is not offered on a flagged story.
- A story whose time is over is not checked: the player reads that it is no longer in the news.
- The flag stays when a game master or another hacker changes the story. Only an administrator removes it.
- A hacker in a breached network sees the mark too, but cannot check the story there.
- The flag and its removal make no text old: a player has not to read the story again, and a hacker who is changing it can still save. A game master who is editing the story is told that it has changed, and keeps the typed values.
- The Hacking log names the kinds **Story flagged as fake**, **Story checked, no proof found** and **Fake flag removed**. A check has the character's cybersecurity level at that moment.

## Acceptance criteria

- Only a character with Access Cybersecurity is offered **Flag as fake**, and the server refuses the others. Cancelling the confirmation sends nothing.
- A level 3 defender flags a level 3 hacker's story and not a level 4 one's.
- The answers for a real story and for a stronger hacker's story are identical, in content and in form, with an API test.
- The mark appears for every reader without reloading, and no player answer holds the hacker or the flagger.
- Two characters who flag the same story at the same moment leave one flag.
- A story that has ended can no longer be checked.
- An administrator removes the flag, and it can be set again.
- Every check, successful or not, and every removed flag is in the Hacking log.
- All labels and messages are in English and Italian.

## Verification

- Domain, integration and API tests cover the rules above.
- Management-client tests cover the flag and its removal.
- Web client tests cover both answers, the mark in the list and in the story, and English and Italian. Storybook gets stories for a flagged story and for “No proof found.” ([SPEC-52](SPEC-52-storybook.md)).
