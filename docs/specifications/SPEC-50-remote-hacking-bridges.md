# SPEC-50: Remote hacking through bridges

> **Changed on 2026-12-26 (Phase G grooming, approved by the user):** the rules on who can be breached, how targets are shown and what a hacker never sees moved to [SPEC-68](SPEC-68-network-breach.md), because every breach needs them. Remote hacking now starts on the **Computer** screen, from the network the hacker is signed in to, and no longer after breaching a first network. The former open decisions are settled in SPEC-68 and [SPEC-69](SPEC-69-inbox-and-storage-protection.md).

## Purpose and scope

Normally a hacker breaches a network from that network's own sign-in screen, so they must reach one of its terminals. **Remote hacking** lets a very skilled hacker attack a second network from the one they are signed in to, using a terminal registered for both as a **bridge**. Everything done through a bridge is harder.

The mechanic is optional for a LARP: it needs a skill with the new **Gives Remote Hacking** game flag, and organizers who give no character that flag never see it.

Requested by the user on 2026-12-06, during the backlog grooming after Phase D.

## Dependencies

- Game flags ([MANAGER-02](legacy-features/manager-tabs/MANAGER-02-skills.md)), hacking rules and settings ([SPEC-26](SPEC-26-hacking-game-settings.md)), and challenges ([CROSSCUT-03](CROSSCUT-03-server-authoritative-hacking-challenges.md), [SPEC-64](SPEC-64-hacking-challenge-screen.md)).
- The breach ([SPEC-68](SPEC-68-network-breach.md)) and everything done inside it: [WEBFORM-16](legacy-features/webforms/WEBFORM-16-network-account-list.md), [WEBFORM-11](legacy-features/webforms/WEBFORM-11-hacked-files.md), [WEBFORM-12](legacy-features/webforms/WEBFORM-12-hacked-inbox.md), [WEBFORM-14](legacy-features/webforms/WEBFORM-14-hacked-news.md) and [SPEC-56](SPEC-56-planting-fake-news.md).
- Device registration ([SPEC-41](SPEC-41-device-registration.md)), the **Computer** screen ([WEBFORM-22](legacy-features/webforms/WEBFORM-22-computer-console.md)), and alerts and tracking ([SPEC-70](SPEC-70-breach-alerts-and-tracking.md)).

## Observed legacy behavior

There was no remote hacking.

## Product model

### Remote hacking flag

- MANAGER-02 gains the game flag **Gives Remote Hacking** (Italian **Consente hacking remoto**), in the Simulated hacking area. Like the improvement flags, it counts only when the character also owns a skill with Access Hacking.

### Bridges

- A network A is a **bridge** to another enabled network B when at least one registered device is registered for both. Organizers create and remove bridges through device registrations. The hacker need not use that device.

### Starting

- The Computer screen gets a section **Remote hacking** (Italian: **Hacking remoto**), shown only with the flag. It lists the networks that the signed-in network A bridges to, by name. The network itself is not in the list: it is hacked from its own sign-in screen.
- With no bridge, the section says “No other network can be reached from here.” (Italian “Da qui non si raggiunge nessun'altra rete.”).
- Choosing network B starts a challenge at B's protection level plus the remote difficulty bonus. No plug is accepted. When that sum is 0, the network opens at once.
- The bridge is checked again whenever a challenge starts. If it is gone, the challenge is refused with `errors.bridgeGone`: “This network can no longer be reached from here.” (Italian “Questa rete non è più raggiungibile da qui.”). What is already open stays open until the breach ends.

### During a remote breach

- Inside B everything works as in SPEC-68: the same nodes, news, planting, copies to a datapad, and what a hacker never sees.
- The hacker stays signed in to A. The breach belongs to that character session, and ends with it: the sign-in rules and the device's registration are checked for A only. **Leave**, 2 minutes without contact, and the end of the game day end it as in SPEC-68.
- Of network B, only being disabled ends the breach. Removing the bridge does not, also when the bridge was the hacker's own device.
- **Leave** goes back to the Computer screen. When the breach ends in another way while the session on A goes on, the page shows the text of SPEC-68 and goes back there too, never to a sign-in screen, because opening one would sign the hacker out of A.
- Stolen copies go to a datapad here too, never straight to the hacker's Storage, though it is near.

### Harder through a bridge

- The **Hacking** section of the Game settings gains **Remote difficulty bonus** (`remoteDifficultyBonus`, Italian: **Bonus di difficoltà remota**): a whole number from 0 to 10, 2 by default. It is added to the difficulty of every challenge made through a bridge: the network, nodes, messages, folders, files, changing a story, and planting one. So it raises both the hits needed and the cooldown.
- A node, message, folder or file that needs no challenge stays open: the bonus never locks a level 0 thing.
- The bonus is copied into the challenge's initiation event with the other settings.
- **The default was set by a playtest.** Remote hacking must be clearly harder than local hacking, but not impossible for a character with a high hacking level. The result is under [Playtest of the default bonus](#playtest-of-the-default-bonus).

### Alerts and tracking

- The defenders are those of network B, by the SPEC-70 rules. The alert says “Unidentified access” and never names the terminal.
- **Track the origin of the hack** finds the registered name of the device the hacker used.
- The remote bonus does not change the difficulty of tracking.

## Acceptance criteria

- Only a character with both Access Hacking and Gives Remote Hacking sees the section. The list holds only enabled networks that share a registered device with the signed-in one.
- A client cannot name a network without a bridge, nor lower the bonus.
- With the default bonus, a level 1 network is a challenge at 3, a level 0 network one at 2, a level 2 inbox one at 4, and a level 0 inbox opens freely. Each has a test.
- Planting a story through a bridge in a level 1 network is a challenge at 5, and the story gets difficulty 3. Changing it is then a challenge at 3 from inside that network and at 5 through a bridge. Each has a test.
- A bridge removed before a challenge refuses it; one removed during the breach leaves open things open, with a test where the hacker's own device is the only bridge and loses B.
- The breach ends when B is disabled, and when the device loses A, each with a test. A hacker whose device was never registered for B is not cut off.
- Every rule of SPEC-68 on nodes, labels, names and copies also holds here, with API tests.
- The breach routes of B serve a character session signed in to A only while its remote breach of B is open. Before it, after it, and for a third network they refuse it, each with an API test.
- Signing out ends the breach, and **Leave** does not sign the hacker out.
- When B is disabled during the breach, the hacker is back on the Computer screen and still signed in to A, with a web client test.
- The alert text and the choice of tracking are those of a remote breach, and the origin names the right device.
- Administrators can set the bonus with the SPEC-26 rules for validation, history and preview.
- The playtested default is recorded before the row is marked done.
- All labels and messages are in English and Italian.

## Verification

- xUnit tests cover the flag with and without Access Hacking, bridge detection from device registrations, and the bonus in hits and cooldown.
- API tests cover the refusals, the breach through a bridge, and the bonus in the initiation event.
- Management-client tests cover the new flag in the skill dialog and the new setting.
- Web client tests cover the section, the empty list, the breach and **Leave**, in English and Italian. Storybook gets stories for the section ([SPEC-52](SPEC-52-storybook.md)).
- A recorded playtest sets the default bonus.

## Implementation decisions

Made while building it, on 2026-12-31:

- A network that is unknown, disabled, or the signed-in one itself is refused as one without a bridge, with `errors.bridgeGone`, so the answer tells nothing about other networks.
- A character has one remote breach at a time. Opening another network leaves the first, and signing out ends it as **Leave** does.
- While a breach is open, the section offers **Go back to {network}** (Italian **Torna a {network}**) in place of hacking it, also after a reload and when the bridge is gone.
- **Leave** needs no skill, so that a hacker who loses the flag during a breach can still end it. The character session links the breach for the same reason, so a reload finds it without the flag.
- A challenge inside a remote breach that is over is refused with `errors.breachEnded`, so the page goes back to the Computer screen at once.
- The Hacking log lists a challenge for a network under the network that is hacked, as at the hacking access, and not under the one the hacker is signed in to.

## Playtest of the default bonus

Made on 2027-01-01 on a real server with a temporary database. **The default stays 2.**

The players were scripted browsers, not people: they pressed random keys at a steady 0.34 seconds per key, with the default hits and time and no cooldown. They hacked the same level 1 network from its own terminal (difficulty 1, 5 hits) and through a bridge (difficulty 3, 7 hits), 171 games in all. The formula is the exact chance for that typing speed.

| Hacking level | Own terminal | Formula | Through a bridge | Formula |
|---|---|---|---|---|
| 1 | 11 of 21 (52%) | 48% | 1 of 21 (5%) | 17% |
| 2 | 16 of 22 (73%) | 65% | 4 of 21 (19%) | 32% |
| 4 | 18 of 22 (82%) | 87% | 12 of 22 (55%) | 62% |
| 6 | 21 of 21 (100%) | 96% | 19 of 21 (90%) | 84% |

With about 21 games per cell each share is rough, but the formula's value is inside the 95% range of every one. So the formula can also judge the bonuses next to 2, which were not played:

| Hacking level | Bonus 1 | Bonus 2 | Bonus 3 |
|---|---|---|---|
| 1 | 31% | 17% | 9% |
| 2 | 48% | 32% | 19% |
| 4 | 76% | 62% | 48% |
| 6 | 91% | 84% | 73% |

A bonus of 2 is clearly harder for everyone and still leaves a skilled hacker a good chance. With 1, the difference nearly vanishes at high levels. With 3, a low-level hacker has almost no chance. People who type slower than 3 keys a second win less often in both places, so a playtest with real players may still change the default.
