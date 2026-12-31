# SPEC-65: Hacking log

## Purpose and scope

Game masters need to see what hackers and defenders do: to answer questions at the table, to settle disputes, and to react to a break-in in the story. This specification adds a read-only **Hacking log** screen (Italian: **Registro hacking**) to the Management application.

Requested by the user on 2026-12-26, during the backlog grooming before Phase G. It replaces the challenge history that [SPEC-37](SPEC-37-datapad-hacking.md) wanted on each datapad.

This row builds the screen with the entries of the challenge itself ([CROSSCUT-03](CROSSCUT-03-server-authoritative-hacking-challenges.md)). Every later row of Phase G adds its own entries, and lists them in its acceptance criteria.

## Product model

### Entries

| Entry | Added by |
|---|---|
| Challenge started, succeeded, failed (and how), with the plug used | This row |
| Datapad, folder or file opened | [SPEC-37](SPEC-37-datapad-hacking.md) |
| File deleted or restored on a datapad | [SPEC-66](SPEC-66-datapads-as-drives.md) |
| Datapad, folder or file encrypted | [SPEC-67](SPEC-67-datapad-encryption.md) |
| Network breached, breach ended | [SPEC-68](SPEC-68-network-breach.md) |
| Inbox or Storage given a level | [SPEC-69](SPEC-69-inbox-and-storage-protection.md) |
| Inbox, Storage, file or message opened or copied | [WEBFORM-16](legacy-features/webforms/WEBFORM-16-network-account-list.md), [WEBFORM-11](legacy-features/webforms/WEBFORM-11-hacked-files.md), [WEBFORM-12](legacy-features/webforms/WEBFORM-12-hacked-inbox.md) |
| Story changed by a hacker, or put back | [WEBFORM-14](legacy-features/webforms/WEBFORM-14-hacked-news.md) |
| Alert given, tracking tried and its result | [SPEC-70](SPEC-70-breach-alerts-and-tracking.md) |
| Story planted | [SPEC-56](SPEC-56-planting-fake-news.md) |
| Story checked, with the result; flag removed | [SPEC-71](SPEC-71-flagging-fake-news.md) |

- Each entry shows the time, who acted, what happened, the target, the network and device when there is one, and the difficulty and level of a challenge.
- The one who acted is either a character, with its running number and name, or an administrator, with the account name: game masters also restore files, set levels, put stories back and remove flags. An entry nobody made, such as a breach that ran out, names the character it is about.
- Targets are shown with real names, because only game masters read the log: for example the inbox address and the character it belongs to.
- A file, a message's attachment or a folder is named by its title or name, and a story by its headline, though players may have written them. A message is named by the inbox it was opened in, its sender or recipients and its time, never by its title: game masters can read it on the Messages screen.
- An entry never holds a plug code, an access code, the title of a message, or the body of a message, file or story.

### Screen

- The Management navigation gets **Hacking log**, visible to readers and administrators. Nobody can change or remove an entry.
- Entries are listed newest first, 50 per page.
- Filters: event (default: the event of the current game day, else the last one), game day, who acted (one character, or **Game masters**, Italian: **Game master**), network, kind of entry, and a search on the target's name.
- Selecting an entry shows its details. The entries of one network breach can be shown together.
- New entries appear without reloading while the first page is shown, by the live-update rules of the Management application. This is how game masters learn at once of a planted story or a break-in.
- The Datapads screen gets **Show in Hacking log** for the selected datapad.

## Decided when it was built

- An entry keeps the target's name as it was when the challenge started. The names of the character, network, device and administrator are the current ones. The plug's name is the one it had at the start.
- A device that was unregistered keeps its last name in the log.
- An event lists the entries made in its game days. The end of a challenge is listed on the day the challenge started, also when the end of that day cut it off. An entry made between events is found with **All events**.
- When a challenge was won but the target had changed meanwhile, the entry says so, instead of counting it as a success or a failure.
- **Show in Hacking log** shows the datapad's entries of every event, with what is in the datapad. **Show this breach** drops the other filters. Both filters have no field: a line says they are on, and **Clear filters** removes them.
- A live update keeps the open entry open, even when newer entries push it off the first page. Later pages are not reloaded.
- Breaches have entries since [SPEC-68](SPEC-68-network-breach.md). The first entries of an administrator are the levels given to inboxes and Storages ([SPEC-69](SPEC-69-inbox-and-storage-protection.md)).
- A copy taken in a breach has a kind of its own, **Copied** (Italian: **Copia**), since [WEBFORM-11](legacy-features/webforms/WEBFORM-11-hacked-files.md). It is listed for the datapad it went to as well.
- A message read or copied in a breach is named by its inbox, the other side and its time, never by its title: `#raven@enemy (Mira Sol) ← #kael@home · 2026-12-31 14:05`, with `→` for a sent one, since [WEBFORM-12](legacy-features/webforms/WEBFORM-12-hacked-inbox.md). At most three recipients are named, then how many more there are. The time is that of the server. A copied attachment has its own title before that.
- A story changed by a hacker, or put back, is named by its headline, since [WEBFORM-14](legacy-features/webforms/WEBFORM-14-hacked-news.md). When the headline changed too, both are named: `Fleet arrives → Fleet lost`.
- Since [SPEC-70](SPEC-70-breach-alerts-and-tracking.md) there are entries for **Breach noticed** (Italian: **Violazione notata**), **Hack tracked down** (**Attacco tracciato**), **Origin of the hack tracked down** (**Origine dell'attacco tracciata**), and a challenge that was won when nothing was left to find. They name the defender as the one who acted. An alert names the hacker as its target.

## Acceptance criteria

- Every started and ended challenge is in the log once, with the right character, target, result and plug name.
- An entry made by an administrator shows the account name and is found by the **Game masters** filter, with a test entry in this row.
- Filters, paging and the search work together, and a live update keeps the selected entry and the filters.
- Readers see the same as administrators. A character session is refused.
- No entry holds a plug code, an access code, the title of a message, or the body of a message, file or story, with a test that reads the stored entry. Each later row runs that test on its own entries.
- The log can be rebuilt from events.
- All labels are in English and Italian.

## Verification

- Integration tests cover each entry of this row, the filters, paging and rebuilding.
- Management-client tests cover the screen, its filters, live updates, an empty log, and English and Italian labels.
- Each later row tests its own entries.
