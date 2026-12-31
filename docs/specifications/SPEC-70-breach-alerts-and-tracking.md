# SPEC-70: Breach alerts and tracking

## Purpose and scope

A break-in becomes a chase. While a hacker stays inside a network, its cybersecurity characters may notice, and the longer the hacker stays, the more likely it is. A character who got the alert can then **track** the hacker from the **Computer** screen, with a minigame that follows the hacking rules, and find out one by one what was breached.

Requested by the user on 2026-12-26, during the backlog grooming before Phase G.

## Dependencies

- The breach of [SPEC-68](SPEC-68-network-breach.md) and what is recorded in it by [WEBFORM-16](legacy-features/webforms/WEBFORM-16-network-account-list.md), [WEBFORM-11](legacy-features/webforms/WEBFORM-11-hacked-files.md), [WEBFORM-12](legacy-features/webforms/WEBFORM-12-hacked-inbox.md) and [WEBFORM-14](legacy-features/webforms/WEBFORM-14-hacked-news.md).
- The challenge ([SPEC-26](SPEC-26-hacking-game-settings.md), [CROSSCUT-03](CROSSCUT-03-server-authoritative-hacking-challenges.md), [SPEC-64](SPEC-64-hacking-challenge-screen.md)) and plugs ([SPEC-27](SPEC-27-hacking-plugs.md)).
- The notice in the top bar ([SPEC-61](SPEC-61-new-message-notice.md)), the live updates of [WEBFORM-33](legacy-features/webforms/WEBFORM-33-messages.md), and the **Computer** screen ([WEBFORM-22](legacy-features/webforms/WEBFORM-22-computer-console.md)).

## Product model

Approved with the user on 2026-12-26.

### Who can be alerted

A **defender** of a breach is a character that:

- has the breached network;
- owns a skill with **Access Cybersecurity**;
- is Active, and registered for any day of the event the breach happens in;
- is not the hacker.

A defender need not be signed in.

### The chance

- The server adds up the time a hacker spends inside a network over the game day, across all their breaches of it, local and remote. Two of them never overlap, because a second one ends the first (SPEC-68). Leaving stops the count and coming back goes on with it. Each network and each hacker has its own count, and a new game day starts from zero.
- The time counts up to the last contact from the page. While the page is silent nothing is added and no roll happens. When it comes back within the 2 minutes of SPEC-68, the gap is added, and a roll it brings happens then: one for each interval the gap passes. When it does not, the gap never counts. A server that was down is the same as a silent page.
- Each time that total passes another full 3 minutes, each defender who has no alert for the breach going on gets a roll of their own on the server.
- The chance is `min(100, alertChancePerLevel × cybersecurity level)` percent. The cybersecurity level is 1 plus the skills with **Improves Cybersecurity**, as for encryption.
- A defender gets one alert for each breach, and then no more rolls for it.
- One fast raid, shorter than the interval, is never noticed. This is intended: low risk, little loot. Many fast raids in a row can be, because their time adds up (decided with the user on 2026-12-26).
- An alert is about the breach going on when it was rolled: its text, and whether it is remote, come from that breach.
- Tracking covers more: **all that the same hacker did in that network on that game day**, from their first breach of the day to the end of the breach the alert is about. So splitting a raid hides nothing once an alert comes (decided with the user on 2026-12-26). A later breach needs an alert of its own, which then covers the whole day again. This specification calls it the **tracked span**.
- The rolls start when the network opens, also at level 0. Trying and failing to break in raises no alert, and neither does hacking a datapad.

| Setting | Default | Range |
|---|---:|---|
| Alert interval (`alertIntervalMinutes`, Italian: **Intervallo degli avvisi**) | 3 min | 1–60 |
| Alert chance per level (`alertChancePerLevel`, Italian: **Probabilità di avviso per livello**) | 10 % | 0–100, 0 turns alerts off |

Both are in the **Hacking** section of the Game settings. A breach keeps the values in force when it started: its rolls come when the day's total passes the next multiple of its own interval. A LARP with many defenders can lower the chance:

| Cybersecurity level | One roll | After 5 rolls (15 min) |
|---:|---:|---:|
| 1 | 10 % | 41 % |
| 2 | 20 % | 67 % |
| 4 | 40 % | 92 % |

### The alert

- A defender signed in to that network sees it at once in the top bar. One who is not sees it at their next sign-in to that network during the same event.
- The text is “Terminal {name} has been breached” (Italian “Il terminale {name} è stato violato”), with the registered name of the device the hacker is using ([SPEC-41](SPEC-41-device-registration.md)).
- A breach through a bridge says “Unidentified access” instead (Italian “Accesso non identificato”). This row builds the text and the choice below with a test breach; [SPEC-50](SPEC-50-remote-hacking-bridges.md) makes such breaches.
- Alerts come first in the SPEC-61 notice, before news and messages. Two or more new ones show as “{0} breach alerts” (Italian “{0} avvisi di violazione”).
- An alert stays new until the defender closes the notice with **×** or opens the alerts on the Computer screen. The server remembers it, so it is not shown again on another device.

### On the Computer screen

- A character with Access Cybersecurity gets the section **Breach alerts** (Italian: **Avvisi di violazione**): their own alerts of the current event for the signed-in network, newest first, each with its text, the time of the alert, and what this character has found.
- Alerts of the earlier days of the same event stay there. Those of past events do not.
- **Track** (Italian: **Traccia**) works during the breach and after it, on any day of that event, for that character only. A colleague without the alert cannot track it.

### Tracking

- The defender plays a tracking challenge: the SPEC-26 formulas with the defender's cybersecurity level, and without plugs.
- **The difficulty is the highest of:**
  - the hacker's hacking level;
  - the hacker's level plus the boost of a boost plug used in the tracked span, rounded up;
  - the level of a guarantee plug used in the tracked span.

  It counts every plug used in the tracked span so far. So a strong hacker, or one with a strong plug, is hard to track on purpose.
- A tracking challenge keeps the difficulty it started with. A plug the hacker uses during it counts only from the next one, so it never takes away a win.
- A failure starts the normal cooldown for that defender, whatever they were looking for. Its target is the hacker's game day in that network, so it holds for every alert the defender has about it, and each shows the time left. That can tell the defender that the alerts are about the same hacker, but never who it is.
- For a normal breach, **Track** looks for what was breached. For a remote one the defender chooses first:
  - **Track what was hacked** (Italian: **Traccia cosa è stato violato**);
  - **Track the origin of the hack** (Italian: **Traccia l'origine dell'attacco**).

### What a win tells

- **What was hacked:** one thing, the newest of the tracked span, that **no defender has found yet**, through this alert or another one about the same hacker's game day in that network. So a team can split the work and share its findings, and one defender alone is never sure of having seen everything.
  - Things are: an inbox or a Storage opened, a message, folder or file opened or copied, and a story changed. [SPEC-56](SPEC-56-planting-fake-news.md) adds a planted story. A level 0 thing counts like any other.
  - A thing counts once for the game day, at the last time in the tracked span the hacker did something with it. When it was found already, doing the same again does not bring it back, but doing something new to it does: a file found as opened can be found once more when it is copied later.
  - The finding shows to what it was done, and each kind of action the hacker did to it in the tracked span, with its last time: opened, copied, attachment copied, changed, planted. So opening a file again does not hide that it was copied.
  - Copying an attachment is an action on its message, not a thing of its own. The finding says “an attachment was copied” (Italian “è stato copiato un allegato”), without its title.
  - The things are shown so:

    | Thing | Shown as |
    |---|---|
    | Inbox, Storage | The label and the kind the hacker saw (SPEC-68): the inbox address, or the Storage's GUID when there is no open inbox |
    | Folder, file | The same label of its Storage, and the folder's or file's name |
    | Message | The inbox's address, the sender or recipients by address, and the time of the message; never its title or text |
    | Story | Its headline |

  - No finding holds a character's name, not even the hacker's.
- **The origin:** the registered name of the device the hacker used in the breach the alert is about. Each defender finds it for themselves.
- With nothing left to find, **Track** answers “Nothing more to find.” (Italian “Non c'è altro da trovare.”, `errors.nothingToTrack`), with no game. When a colleague finds the last thing during the game, a win gives the same text and starts no cooldown.
- A breach that is still going on can give more later.
- A finding stays in the defender's list for the rest of the event. Tracking does not disturb the hacker, who is told nothing.

### For game masters

- The Hacking log ([SPEC-65](SPEC-65-hacking-log.md)) shows each alert, each tracking challenge, and each finding, with real names.

## Decided when it was built

- A plug counts for the difficulty when it was used in a breach of the tracked span. Breaking in never adds one, because a network takes no plug ([SPEC-27](SPEC-27-hacking-plugs.md)).
- What the hacker sees inside an unlocked folder needs no opening of its own, so only the folder is a thing until a file in it is read or copied.
- Reading an item again is recorded, so that a finding shows the last time.
- The hacker's level, the name of the device and the two settings are those of the moment the breach started.
- A gap of less than one second between two contacts waits for the next contact, so no time is lost or counted twice.
- Opening the Computer screen marks the alerts listed there as seen. They keep their **New** mark until the player leaves the screen. An alert that comes while the screen is open stays new until **×**, or until the screen is opened again.
- When no answer comes to the closing of the notice, it stays closed on that device until the next sign-in.
- During a cooldown the **Track** buttons are off and show the time left.
- A win that finds nothing more shows a warning with only **Close**.

## Acceptance criteria

- Each condition on a defender has a test, the hacker with cybersecurity skills and a defender registered only for another day of the event included.
- With a fixed random source: no roll before a total of 3 minutes, one roll for each defender at each interval, one alert at most for a breach, and none while no breach is going on.
- Two breaches of 2 minutes by the same hacker in the same network on one game day give each defender one roll, 1 minute into the second. Two such breaches of different networks, by different hackers, or on different game days give none. Each has a test, and one covers a server restart between the two.
- When a remote breach starts while the same hacker's local breach of that network is open, the first ends, the count goes on, and the next roll is about the second.
- A hacker copies a file in a breach of 2:50 that raises no alert, comes back, and does nothing until the alert comes. Tracking that alert finds the copy, and a plug used in the first breach counts for the difficulty. What the same hacker did in another network, on another game day, or in a breach after the alerted one is not found, nor is what another hacker did. Each has a test.
- With two alerts about the same hacker's game day in a network, a thing found through one is not found again through the other.
- A chance of 0 never alerts and one of 100 alerts every defender at the first roll. A setting changed during a breach does not change that breach.
- An alert reaches a signed-in defender without reloading, and the others at their next sign-in to that network, also on the next day of the event, and never in another event or another network.
- The notice shows alerts, news and messages together in that order, and an alert closed on one device is not new on another.
- The difficulty has a test for no plug, a boost of 0.5, a guarantee plug above and one below the hacker's level, and a plug used after the alert. A stronger plug used during a tracking challenge leaves its win as it is and raises the next one, with a test.
- A tab closed after 1:30 gives no roll. One that comes back 1:40 later has a total of 3:10 and gives one roll. Each has a test.
- Two defenders who win at the same moment find different things. Three things and two defenders take three wins in all.
- A file opened, found, and then copied is found again, with both actions. One copied and then opened again shows both. A story planted and then changed shows both. A file opened, found, and opened again is not found again. Each has a test.
- A finding for a copied attachment names the message and holds no attachment title, with an API test.
- A finding never holds a character name, a locked or open message's title, or any text, with an API test for each kind of thing.
- A character without the alert, without Access Cybersecurity, or signed in to another network is refused, as is an alert of a past event.
- **Track the origin** is offered only for a remote breach, and its win gives the device name.
- A failed track blocks both choices for the cooldown, also through the defender's other alerts about the same hacker's game day in that network. It does not block an alert about another hacker or another day, nor another defender. Each has a test.
- Rolls go on after a server restart during a breach. With a total of 2:30, a server that is down for 60 seconds, and a page that then comes back, the total is 3:30 and each defender gets one roll. With an interval of 1 minute, a gap that passes two intervals gives two rolls, and still one alert at most. Each has a test.
- Every alert, every tracking challenge with its result, and every finding is in the Hacking log.
- All labels and messages are in English and Italian.

## Verification

- Domain and integration tests cover the rolls, the difficulty, the findings and their order, with a fake clock and random source.
- API tests cover every refusal, and that a client can choose neither the chance nor the finding.
- Management-client tests cover the two settings and the log entries.
- Web client tests cover the notice, the section, both choices, the game's end texts, and English and Italian. Storybook gets stories for the notice with an alert, the list, and a finding of each kind ([SPEC-52](SPEC-52-storybook.md)).
