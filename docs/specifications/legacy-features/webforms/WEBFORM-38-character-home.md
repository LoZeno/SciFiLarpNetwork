# Web feature: Character home

**Legacy route:** `Default.aspx`.

## Observed behavior

Looks up the default network title and, when a character is present in session, displays that character's name. Other application navigation is provided by the page master.

## Dependencies

- The character session of [SPEC-43](../../SPEC-43-network-sign-in.md) and the signed-in page with **Sign out** of [WEBFORM-26](WEBFORM-26-end-session.md).
- The game flags of [MANAGER-02](../manager-tabs/MANAGER-02-skills.md), and owned skills as in [MANAGER-12](../manager-tabs/MANAGER-12-character-skills.md) and [SPEC-51](../../SPEC-51-talent-prerequisites-species-types.md).

## Decisions

Approved with the user on 2026-12-17:

- **Features.** Home lists only features that work, with no "coming soon" entries. Each later row adds its own.
- **Empty menu.** Until the first feature ([WEBFORM-34](WEBFORM-34-contacts.md)), or when the character may open none, home says "No features are available yet." ("Nessuna funzione è ancora disponibile.")
- **Missing skill.** A feature the character lacks the skill for is hidden, not shown locked.
- **Identity.** Home shows the character's title and name, and its inbox address (`#<inbox name>@<network code>`) when it has an open inbox on this network.
- **Look.** Features are a grid of HUD tiles, in one column on phones.
- **News on the tiles** (decided by the user on 2026-12-21). A tile whose area can have something unread says so beside its name, such as “News: 3 unread” or “Messages: no unread”. The number comes from the server and changes without reloading, by the live updates of [WEBFORM-33](WEBFORM-33-messages.md). Areas with nothing to count, such as Contacts, show only their name. Each row adds its own: messages with WEBFORM-33 (row 71), which also builds the shared tile text, and news with [WEBFORM-36](WEBFORM-36-news-feed.md) (row 73).
- **Way back.** Every other page of a signed-in character has a **Home** button in the network's bar. It is built with the first such page (WEBFORM-34). Replaced on 2026-12-21 by **Home** in the Navigation pane of [SPEC-58](../../SPEC-58-web-client-layout-and-navigation.md).
- **Settings.** Home adds no settings: the network's name, theme and background are already configured per LARP.
- **The address `/`** still opens network selection, also while a character is signed in. On a device with one network it goes on to sign-in, which signs the character out; opening home instead would show the previous player's character to the next one.
- **The server builds the menu.** The session resource carries one link for each feature the character may open. Game flags are read on every request, from all owned skills: bought, species baseline, and archived ones the character still has.
- **Direct access.** An endpoint that needs a game flag checks it itself, after the session check, and refuses with `errors.characterSkillRequired`.
- **Open to everyone** (changed by [SPEC-55](../../SPEC-55-game-settings.md) on 2026-12-18). A feature whose **Open to everyone** switch is on is linked and allowed for every character, as if the character had its access flag; the endpoint checks the flag or the switch.

## Acceptance criteria

- Authenticated users see their active character identity and only the routes/actions allowed for that character.
- Anonymous users see a useful sign-in/network-selection entry point; missing or expired character context is handled without an exception.
- Home content and navigation are responsive, accessible, and generic/configurable per LARP setting.
- The route does not trust a stale character cookie as authorization; identity is revalidated against the server-side session.
- Available features reflect the character's configured permissions while direct endpoint access is independently authorized.

## Verification

- API tests, with sample features, verify the links with and without the skill, for bought, species and archived skills, after a skill change, the inbox address for an open, closed and missing inbox, and that an endpoint refuses a character without the game flag or without a session.
- Web client tests, with sample features, cover the identity, the inbox address, the tiles and where they lead, features the client does not know, the empty menu, and English and Italian texts.
