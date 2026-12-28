# Cross-cutting specification: Server-authoritative hacking challenges

> **Changed on 2026-12-26 (Phase G grooming, approved by the user):** this specification now covers the server only; the player's screen is [SPEC-64](SPEC-64-hacking-challenge-screen.md). Keys travel in small numbered groups, the hint mode is dropped, and the undefined “alerts” are now [SPEC-70](SPEC-70-breach-alerts-and-tracking.md).

## Purpose and dependencies

Provide the durable, server-authoritative challenge used by every hacking feature of Phase G and by hacker tracking. This specification owns challenge rules and lifecycle; each consuming feature still owns its target eligibility, permitted outcome, and any scoped in-game access it grants.

Implement [SPEC-26](SPEC-26-hacking-game-settings.md), [CROSSCUT-04](CROSSCUT-04-hacking-simulation-rules-update.md), and [SPEC-27](SPEC-27-hacking-plugs.md) first; they define the rules, settings, client contract, and plugs applied here. This row has no player screen and no real target yet: its tests use a test target. SPEC-64 adds the screen and [SPEC-37](SPEC-37-datapad-hacking.md) the first real target.

The challenge is a LARP mechanic, not a real security boundary. It must not be used to protect real infrastructure, application credentials, or operating-system resources.

## Challenge creation and authoritative rules

- Challenge creation requires an authenticated character and a consuming feature's authorized command. The character comes from a character session ([SPEC-43](SPEC-43-network-sign-in.md)) or a hacking session ([SPEC-68](SPEC-68-network-breach.md)). Revalidate the actor, target, network/event scope, target eligibility, current protection, actor skill, relevant game configuration, and cooldown at command time. Never accept these authoritative values from the client.
- A challenge is of one of two kinds. A **hacking** challenge uses the hacking level and needs Access Hacking. A **tracking** challenge uses the cybersecurity level and needs Access Cybersecurity (SPEC-70). Everything else is the same.
- Issue an unpredictable challenge ID and a server-side secret target character from the configured alphabet, together with the duration and required-hit count. Never reveal the target character in a response, URL, log, or client-visible error.
- Resolve the difficulty from the consuming target, the actor's level, any applicable plug ([SPEC-27](SPEC-27-hacking-plugs.md)), and the active game settings on the server, and copy those settings into the initiation event. Derive the required hits and duration with the formulas of [SPEC-26](SPEC-26-hacking-game-settings.md).
- Apply a plug with `IHackingPlugUses` ([SPEC-27](SPEC-27-hacking-plugs.md)). Give it the actor's hacking level (none without Access Hacking), the target and the final difficulty. It appends the use to the caller's Marten session. Append the start of the challenge to the same session and save once. After a `ConcurrencyException`, start again in a new session: nothing was spent.
- A challenge whose final difficulty is 0 is not needed; asking for one opens the target and creates none. The final difficulty is the target's level plus the bonuses of the consuming feature, which decides whether a bonus also applies to a level 0 target. It does for a network through a bridge (SPEC-50) and for planting a story ([SPEC-56](SPEC-56-planting-fake-news.md)). It does not for a level 0 node, message, folder or file.
- Client-submitted difficulty, skill, deadline, progress, target character, outcome, and event payloads are never accepted as authority.
- A challenge has a single authenticated actor, one target, immutable initial rules and deadline, versioned progress, and one terminal outcome.
- **One at a time.** A character has at most one running challenge. Starting another is refused with `errors.challengeRunning`: “You are already in a challenge.” (Italian “Hai già una sfida in corso.”). The same session can ask for its running challenge and continue it, for example after a page reload.

## Keys

- The client numbers the keys of a challenge from 1 and sends them in groups: whenever no request is on its way, it sends every key waiting, up to 5 seconds' worth at the cap. So a slow connection, or an outage of up to 5 seconds, delays the answer but costs the player no keys. After an outage longer than the 10 seconds the server saves up (below), the keys beyond them have to wait, and some may not fit before the end.
- The server works through a group in order. For each key, a hit adds one to progress, a penalty character takes one away, never below zero, and any other key changes nothing. After every key it draws a new target character and new penalty characters from a cryptographically secure random source.
- A group is one event, with the numbers of its first and last key, the progress after it, and the characters drawn for the next key.
- The server knows the number of the next key.
  - A group already handled is not played again; the answer is the current state.
  - When only the first part of a group was handled, the server plays the rest.
  - A group that skips a number is refused, and the client sends the missing keys again.
  - Two groups at the same moment are saved one after the other, each checked on the state the first one left.
- **Cap.** The server lets keys in at the SPEC-26 rate, counted from the start of the challenge, and saves up at most 10 seconds' worth: twice the outage promised above, so retries and slow answers fit too. Keys above that are throttled: they do not count, change nothing, and trigger no consequence. Their numbers are not used up: the answer gives the number of the next key as always, and the client keeps the keys from that number on and sends them again at the pace of the cap. A separate flood limit above the cap bounds abusive traffic.
- **End of the time.** The server's clock decides. Every answer carries the seconds left, never a clock time. Keys that reach the server up to 10 seconds after the end still count, so a slow answer or an outage of 5 seconds that crosses the end robs the player of nothing. No new keys are saved up in those 10 seconds, so waiting gains nothing. The client takes no key after the end, and says when it has none left to send; the server then ends the challenge at once. Without that word, it ends after the 10 seconds. The cooldown counts from the end of the time.

## Outcomes

- A challenge ends once: in success, or in failure. Giving up, running out of time, and the end of the session or of the breach the challenge is part of, are failures, and the event says which one it was.
- The server ends a challenge that ran out of time even if the player has gone, also after a restart.
- **Cooldown.** By the SPEC-26 rule, a failure stops the same character from starting on the same target for a time proportional to the difficulty. A refusal answers `errors.challengeCooldown` with the seconds left, saves no event, and does not make the wait longer.
- The Hacking section of the Game settings (`gameSettings.hackingHint`) says when a change applies: to challenges and encryptions started afterwards, and at once for **Show levels to hackers**. It no longer says that the values wait for an update.
- **Success and what it opens are one commit.** The success and the access the consuming feature grants are appended in the same Marten session.
- **A target that changed.** At success the server checks the target again. It works out the difficulty again from the target's level now, with the bonuses copied at the start, such as the remote bonus of SPEC-50 or the planting bonus of SPEC-56. If the target is gone, or that difficulty is higher than the one played, nothing opens, no cooldown starts, and the answer is `errors.challengeTargetChanged`: “The target has changed. Try again.” (Italian “Il bersaglio è cambiato. Riprova.”). A tracking challenge is the exception: it keeps the difficulty it started with (SPEC-70).
- A success opens only what the consuming feature names. That feature checks authorization again on every later read, edit and copy.
- Failed challenges never disclose protected data.

## API

- Expose creation, sending keys, giving up, and the current state as typed MVC/Siren actions with stable machine-readable errors. Siren links and actions are discoverability only, never security checks: every request authenticates and authorizes the actor and target.
- Return only what the client needs: the challenge ID, the target (its kind and ID, which the client sent), the seconds left, the hits needed and made, the number of the next key, the keystroke cap, and the outcome. After a failure, also `cooldownSeconds`, the wait before the next try on the target; it is left out when there is none.
- Starting a challenge carries a client request id, by the rules of the [event-sourced domain](../architecture/event-sourced-domain.md) document, so a start whose answer was lost never spends two plug uses. `close-start` closes the id of such a start: either it had been done, and the answer names its challenge, or a late copy is refused and spends no plug.

## Event sourcing and consistency

- Command handlers follow [SPEC-24](SPEC-24-event-store-runtime.md): load with `FetchForWriting`, append, and commit with one `SaveChangesAsync`.
- Register every challenge event type with Marten. Record the actor, target, time, challenge and correlation IDs, outcome, and settings version; never a sign-in secret or a plug code.
- The “one at a time” rule is guarded by the aggregate that owns it, so of two starts at the same moment one is refused.
- Running challenges and cooldowns are rebuilt from events after a restart.
- Each challenge event feeds the Hacking log ([SPEC-65](SPEC-65-hacking-log.md)).

## Decided when it was built

- One stream per character holds its challenges and cooldowns. Its version check allows one challenge at a time and puts groups of keys in order.
- A feature registers an `IChallengeTarget` for its kind of target. It says who may try the target, its name, its level and its bonus, and appends what a success opens to the challenge's own Marten session. A bonus that does not count at level 0 is given as 0 there. A target that is not protected, or is already open to the character, has level 0 and no bonus. Opening one that is already open appends nothing. Since [SPEC-37](SPEC-37-datapad-hacking.md) a target also says the version it was read at, and gets its own state back when a success opens it, so it can record which version was won.
- Since [SPEC-65](SPEC-65-hacking-log.md) the target's name, and the datapad it is on, are saved with the start and the end of the challenge, for the hacking log. The name must follow the log's rules: a real name, never the title of a message.
- All challenges use `/api/v1/device/hacking-challenges`. `GET` gives the session's running challenge and the start action. `POST` starts one, with `requestId`, `target` (the kind), `targetId` and `plugCode`. `POST …/{id}/keys` takes `firstKey`, `keys` and `noneLeft`, and `POST …/{id}/give-up` ends it. `POST …/closed-requests` takes the `requestId` of a start whose answer was lost and closes it, as at the workbenches. Since [SPEC-64](SPEC-64-hacking-challenge-screen.md) every character session links to them.
- A start on an unprotected target answers 204: the target is open and there is no challenge. It still needs the access skill.
- A tracking challenge without Access Cybersecurity is refused with `errors.characterSkillRequired`.
- `noneLeft` counts only once the time is over by the server's clock.
- A group has at most 400 keys. A group after a gap is refused with `errors.challengeKeysMissing`.
- A character starts at most 10 challenges a minute (`errors.tooManyChallenges`), because every start is saved for good. Opening a target without a challenge does not count: only the first time saves an event.
- The flood limit is 1500 requests a minute for each device, set by `HackingChallenge:RateLimit:PermitLimit` and `WindowSeconds`. A player at the highest cap who sends every key alone makes 1200.
- A challenge ends with its character session. The server also looks once a minute, and at start-up, for challenges that are over. Any request of the same character ends an overdue one at once. The cooldown is the same either way, because it counts from the end of the time or of the session.
- A challenge won on a changed target ends with its own outcome, not as a failure, so it sets no cooldown.
- Every event of a challenge, and those saved with it, carries the challenge ID as its correlation ID.
- The secret characters are stored in the events, which only the server reads. Their type hides them when it is written to a log.

## Acceptance criteria and tests

- Formula tests use the SPEC-26 test vectors and cover both kinds of challenge, very high levels and difficulties, the refusal without the access flag, plug effects from SPEC-27, and a level 0 target: with no bonus it opens at once, and with a bonus of 2 it is a challenge at 2.
- Cooldown tests prove that each way to fail blocks the same character on the same target for exactly the proportional time, that other characters and other targets are not blocked, that successes and refused starts set no cooldown, that 0 turns it off, and that a settings change does not alter a running cooldown.
- Key tests prove that a repeated group counts once, a half-handled group is finished, a group with a gap is refused, and two groups at the same moment give the same result as one after the other.
- Cap tests prove that groups sent every second and groups sent every 4 seconds let the same number of keys in at the cap, that more than that is throttled, and that throttled keys change nothing. At 3 keys per second, after a 5-second outage in the middle of a challenge whose next group arrives 6 seconds after the last one, all 18 waiting keys are taken. After a 12-second gap, the first 30 of the 36 waiting keys are taken and the other 6 count once each when they are sent again. When the answer to a partly throttled group is lost, sending the group again plays only the keys not taken before.
- Time tests prove that a group arriving 9 seconds after the end counts and one arriving 11 seconds after does not, that no more keys fit than were saved up at the end, and that a client with no keys left ends the challenge at once.
- API tests prove that a client cannot set the actor, target, difficulty, level, hits, progress, target character, time, or result, and that another character or another session of the same character cannot play the challenge.
- Integration tests prove a refused second start, one terminal event, the success and its access saved together or not at all, a target whose level rose during the challenge, also one with a bonus (level 1 with a bonus of 2, raised to 3, does not open), a challenge that ends while the player and then the server are away, and recovery from events.
- No response, log or error holds the target character.
- Retain the repository's .NET coverage gate, localization, and offline operation requirements.
