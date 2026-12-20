# SPEC-56: Planting fake news

## Purpose and scope

Publishing news is a game master tool ([MANAGER-05](legacy-features/manager-tabs/MANAGER-05-news.md)). This specification lets high-level hackers break into a network's news service and **plant** a fake story under a made-up byline, such as propaganda in an enemy network, false orders, or a rumour that starts a panic. Cybersecurity characters can then **flag** a story as fake.

It replaces the news publishing part of the legacy computer console, and is started from the **Computer** screen ([WEBFORM-22](legacy-features/webforms/WEBFORM-22-computer-console.md)). [WEBFORM-14](legacy-features/webforms/WEBFORM-14-hacked-news.md) edits existing stories after a breach; this specification adds new ones.

Requested by the user on 2026-12-18, during the backlog grooming before Phase F. This is an outline: the decisions below are approved, and the open decisions are settled in the grooming before Phase G.

Like every hacking feature, this is a game-only simulation that changes only in-game state ([domain language](../architecture/domain-language-and-scope.md)).

## Dependencies

- The hacking rules, plugs and server-authoritative challenge: [SPEC-26](SPEC-26-hacking-game-settings.md), [SPEC-27](SPEC-27-hacking-plugs.md), [CROSSCUT-03](CROSSCUT-03-server-authoritative-hacking-challenges.md), presented with [CROSSCUT-02](CROSSCUT-02-cinematic-hacking.md).
- The game settings of [SPEC-55](SPEC-55-game-settings.md), the news of [MANAGER-05](legacy-features/manager-tabs/MANAGER-05-news.md) and the feed of [WEBFORM-36](legacy-features/webforms/WEBFORM-36-news-feed.md), and the breached news of [WEBFORM-14](legacy-features/webforms/WEBFORM-14-hacked-news.md).
- The **Computer** screen of [WEBFORM-22](legacy-features/webforms/WEBFORM-22-computer-console.md) (row 83), where planting starts.
- The game flags of [MANAGER-02](legacy-features/manager-tabs/MANAGER-02-skills.md): Access Hacking and Improves Hacking for planting; Access Cybersecurity and Improves Cybersecurity for flagging.

## Product model

Approved with the user on 2026-12-18.

### Planting a story

- A hacker plants a story only after a successful CROSSCUT-03 challenge against the target network's news service.
- The challenge difficulty is a news difficulty (per network or per story, see Open decisions) plus a **planting bonus**, a game setting of SPEC-55.
- Only hackers whose hacking level reaches a **minimum planting level**, a game setting of SPEC-55, can try.
- The story has a title, a content Markdown body without pictures or videos, and a **byline**: free text chosen by the hacker. The byline is never linked to a character record, but its text can match a real character's name (see the open decisions).
- A hacker can have one live planted story per network at a time, and a planted story has a short maximum life, a game setting of SPEC-55.
- Players see a planted story in the feed like any other story.

### Story model

- A news story gets an optional **byline**. When a story has one, players see it instead of the author; the real author stays on the story for game masters only. This amends the author rules of [MANAGER-05](legacy-features/manager-tabs/MANAGER-05-news.md) for planted stories, whose real author is the hacker character, and the display author of [WEBFORM-36](legacy-features/webforms/WEBFORM-36-news-feed.md).

### Game master control

- The Management News screen marks planted stories and shows the real author (the hacker character), the time, and the challenge.
- Game masters can end a planted story at once, as any story, by moving its end time.
- Every plant is an auditable event with the hacker, the network, the story and the time.

### Flagging a story as fake

- Cybersecurity characters (with Access Cybersecurity) can **flag** a story as fake.

## Open decisions

To settle in the grooming before Phase G:

- The default values of the minimum planting level, the planting bonus and the maximum life, and whether the news difficulty is per network or per story.
- Flagging: whether it needs its own challenge (for example at the planter's hacking level against the flagger's cybersecurity level), whether a wrong flag on a real story is allowed and what it costs, what readers see on a flagged story (a mark, the flagger's name, or the story hidden), and whether a successful flag reveals the hacker.
- A byline that matches a real character's name looks like a real story by that character: allow it as intended play, refuse bylines that match an active character's name, or give planted bylines a different look.
- Whether game masters are notified of new planted stories and flags as they happen.
- Whether a planted story can be planted through a bridge ([SPEC-50](SPEC-50-remote-hacking-bridges.md)).

## Acceptance criteria

- Only a hacker who passes the level check and a server-side challenge can plant a story; the client cannot set the difficulty, the outcome, the network, or the real author.
- A planted story appears in the target network's feed with its byline. The feed never shows players the real author; whether a successful flag reveals the hacker is settled in the open decisions.
- Game masters see every planted story with its real author and can end it.
- Cybersecurity characters can flag a story as fake, by the rules settled in the open decisions before this row starts.
- The limits on live stories and story life are enforced on the server.
- All labels and messages are in English and Italian.

## Verification

- Domain and integration tests cover the level check, the challenge and its difficulty, the byline, the live-story limit, the maximum life, flagging, and the audit events.
- API tests show a client cannot forge the outcome, the difficulty, the network or the real author.
- Management-client tests cover the planted mark, the real author, and ending a planted story.
- Web client tests cover planting, the feed view of a planted story, and flagging, in English and Italian.
