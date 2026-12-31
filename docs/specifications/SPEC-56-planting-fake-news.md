# SPEC-56: Planting fake news

> **Changed on 2026-12-26 (Phase G grooming, approved by the user):** planting starts inside a breached network, not on the Computer screen. The former open decisions are settled, and flagging is now [SPEC-71](SPEC-71-flagging-fake-news.md).

## Purpose and scope

Publishing news is a game master tool ([MANAGER-05](legacy-features/manager-tabs/MANAGER-05-news.md)). This specification lets high-level hackers who have breached a network **plant** a fake story there under a made-up byline, such as propaganda in an enemy network, false orders, or a rumour that starts a panic.

It replaces the news publishing part of the legacy computer console. [WEBFORM-14](legacy-features/webforms/WEBFORM-14-hacked-news.md) changes existing stories after a breach; this specification adds new ones.

Requested by the user on 2026-12-18, during the backlog grooming before Phase F.

Like every hacking feature, this is a game-only simulation that changes only in-game state ([domain language](../architecture/domain-language-and-scope.md)).

## Dependencies

- The breach of [SPEC-68](SPEC-68-network-breach.md), and the breached news page of WEBFORM-14.
- The challenge: [SPEC-26](SPEC-26-hacking-game-settings.md), [CROSSCUT-03](CROSSCUT-03-server-authoritative-hacking-challenges.md), [SPEC-64](SPEC-64-hacking-challenge-screen.md).
- The game settings of [SPEC-55](SPEC-55-game-settings.md), the news of MANAGER-05, the feed of [WEBFORM-36](legacy-features/webforms/WEBFORM-36-news-feed.md), and tracking ([SPEC-70](SPEC-70-breach-alerts-and-tracking.md)).

## Product model

### Settings

In the **Hacking** section of the Game settings:

| Setting | Default | Range |
|---|---:|---|
| Minimum planting level (`minimumPlantingLevel`, Italian: **Livello minimo per notizie false**) | 3 | 1–20 |
| Planting bonus (`plantingBonus`, Italian: **Bonus di difficoltà per notizie false**) | 2 | 0–10 |
| Life of a planted story (`plantedStoryHours`, Italian: **Durata di una notizia falsa**) | 4 h | 1–72 h |

### Planting a story

- The breached network's **News** offers **Plant a story** (Italian: **Pubblica una notizia falsa**) to a hacker whose hacking level reaches the minimum. Others do not see it, and the server refuses them.
- The hacker plays a challenge at the network's protection level plus the planting bonus, at least 1. No plug is accepted. The network's news service is the cooldown target.
- A success opens the editor and allows one story in this breach.
- The story has a title, a content Markdown body without pictures or videos, and a **byline**, all by the MANAGER-05 rules for length and text. The byline is required, 1–64 characters after trimming, without control characters.
- **Any byline is allowed**, also one that matches a real character's name. That is good play, decided by the user. The byline is never linked to a character record.
- The story starts at once and ends when its life is over. The hacker chooses neither.
- A hacker can have one live planted story per network. While it lives, another is refused with `errors.plantedStoryLive`: “Your last story is still online.” (Italian “La tua ultima notizia è ancora in rete.”), before any challenge.
- Saving carries a client request id, by the rules of the [event-sourced domain](../architecture/event-sourced-domain.md) document.

### Story model

- A news story gets an optional **byline**. When a story has one, players see it as the display author of WEBFORM-36; the real author stays on the story for game masters only. This amends the author rules of MANAGER-05: the real author of a planted story is the hacker's character.
- The story's hacking difficulty is the network's protection level when it was planted plus the planting bonus, at least 1. Another hacker can change it by WEBFORM-14 at that difficulty. The remote bonus of [SPEC-50](SPEC-50-remote-hacking-bridges.md) is never part of it: it counts only for the hacker who comes through a bridge.
- Players see a planted story in the feed, and in the notice of new news, like any other story.

### Game master control

- The Management News screen marks a planted story **Planted** (Italian: **Falsa**) and shows the byline, the real author, the time, and the challenge.
- Administrators can end it at once, or change it, as any story.
- The planting appears live in the Hacking log ([SPEC-65](SPEC-65-hacking-log.md)); there is no other notice for game masters.

### Tracking

- A planted story is one of the things tracking can find (SPEC-70), as its headline and “planted”. A defender can learn that way that a story is fake, as a reward. It names no hacker.

## Decided when it was built

- The minimum level is checked when the challenge starts and when it is won, not when the story is saved. A challenge that was won stays good for its one story until the breach ends, also when a game master raises the minimum meanwhile.
- The network's level, the bonus and the life are read when the story is saved. So the story can get another difficulty than the challenge had, when a game master changes them in between. The mark in Management keeps the difficulty of the challenge.
- A story starts on the whole minute it is planted in, as every story of a game master does. Seconds in its start would tell players that it was planted.
- A second story in the same breach needs another challenge, also after a game master ended the first one.
- **Plant a story** stays in the news while the last story is still online. The refusal comes when the challenge starts.
- Every other hacker needs the usual challenge to change a planted story, and so does the one who planted it.
- The Management list and details name the byline first and the real author after it, in brackets. **End now** (Italian: **Termina ora**) asks first.
- A game master's edit of a planted story must send its byline, and one of any other story must send none.
- Ending a story early is not in the Hacking log, which holds what hackers do.
- When the answer to a planting was lost and the hacker changes the text before trying again, the first text stays online if it had been saved. No second story is planted.

## Acceptance criteria

- A level 2 hacker is refused and a level 3 one is not, with the default settings. A boost plug from the same breach does not help to reach the minimum.
- Only a won challenge in the same breach lets a story be saved, once. The client cannot set the difficulty, the outcome, the network, the times or the real author.
- With a network at level 0 and at level 3, the difficulty is 2 and 5.
- A planted story shows in the feed with its byline, and disappears after its life. No player answer holds the real author. Neither the feed, the story nor the notice tells that it was planted, with an API test; only a tracking finding (SPEC-70) and the **Flagged as fake** mark ([SPEC-71](SPEC-71-flagging-fake-news.md)) do.
- A body with a picture or video is refused with `errors.playerMediaNotAllowed`.
- A second story while the first lives is refused, and allowed once it has ended, also when a game master ended it.
- Game masters see every planted story with its real author and can end it.
- Every planted story is in the Hacking log, with its real author, and appears there without reloading.
- A changed setting applies to the next planting, never to a story already online.
- All labels and messages are in English and Italian.

## Verification

- Domain and integration tests cover the level check, the difficulty, the byline, the one live story, its life, and the events.
- API tests show a client cannot forge anything the server decides.
- Management-client tests cover the settings, the mark, the real author, and ending a planted story.
- Web client tests cover planting, its refusals, and the feed view of a planted story, in English and Italian. Storybook gets stories for the editor ([SPEC-52](SPEC-52-storybook.md)).
