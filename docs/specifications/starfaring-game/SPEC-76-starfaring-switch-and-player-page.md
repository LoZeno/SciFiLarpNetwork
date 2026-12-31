# SPEC-76: Starfaring switch and player page

Status: proposed, waiting for the user's approval.

## Purpose and scope

Game masters switch the card game on or off in **Game settings**. While it is on, every signed-in character has a page for it, named as game masters named the game.

## Dependencies

- [SPEC-75](SPEC-75-starfaring-cards-and-names.md) for the name of the game.
- [SPEC-55](../SPEC-55-game-settings.md) for the settings screen and its sections.
- [Network sign-in](../../architecture/network-sign-in.md) for the character session and its features.
- [SPEC-58](../SPEC-58-web-client-layout-and-navigation.md) for the home, the navigation and the page frame.

## The switch

A new section **Card game** (Italian: **Gioco di carte**) in Game settings, with its own event stream, version, **Restore defaults** and **Save**, like the other sections.

| Setting | Italian | Default |
|---|---|---|
| **Players can play the card game** (`isEnabled`) | **I giocatori possono giocare al gioco di carte** | off |

- The section shows the current name of the game and leads to the **Card game** page of SPEC-75.
- The server reads the switch on every request, so a change applies at once.
- Turning it off asks for confirmation: **Matches going on will end, and invitations will be withdrawn.** (Italian: **Le partite in corso termineranno e gli inviti saranno ritirati.**)

When it is off:

- the tile and the navigation entry are gone;
- every player endpoint of the game answers `errors.cardGameOff`, pictures and rules included;
- invitations are withdrawn and matches end without a winner;
- a player on the page sees **The game is closed.** (**Il gioco è chiuso.**) and a way back to the home;
- the Management page of SPEC-75 goes on working.

Turning it on again brings back no match and no invitation. Players' codes stay the same.

| Code | English | Italian |
|---|---|---|
| `errors.cardGameOff` | The game is closed. | Il gioco è chiuso. |

## The feature

The game is a character feature on the home and in the navigation, open to every character, with no skill needed. The existing `CharacterFeature` needs two additions:

| Addition | Why |
|---|---|
| A condition that the card game is on, like the one for a product to collect | The feature is listed only then |
| A name that can come from the theme instead of the localization files | The feature is called what the game is called |

- Its endpoints carry the character session check, and check the switch themselves.
- The tests that check that every feature has a name and guards its endpoints cover this one too.
- The page's address is `/networks/{code}/card-game`. It never contains the name of the game, so renaming breaks no address.

## The name on the page

The name of the game appears in all these places. None of them has “Starfaring” written into the client.

| Place | Text |
|---|---|
| Page heading | the name |
| Browser tab, while the page is open | the name, then the usual title |
| Home tile and navigation entry | the name |
| Invitations and notices (SPEC-77) | the name inside the sentence |
| Rules panel (SPEC-79) | the name inside the text |

When game masters save a new name, an open page receives the live signal of SPEC-77 and shows it without a reload. The home and the navigation show it the next time they read the character session, which the same signal starts.

A long name wraps in the heading and is shortened with an ellipsis in the navigation. The whole name stays available to screen readers.

## The page

From top to bottom, on a phone 360 px wide as well as on a computer:

1. the heading;
2. the **player's code** (SPEC-77);
3. without a match: join a player, or the open invitation; with one: the table (SPEC-78);
4. the rules panel (SPEC-79).

## Acceptance criteria

- On a new installation the game is off, and players see no trace of it.
- Turning it on shows the tile the next time a home is read; turning it off closes open pages at once.
- With the switch off, no player endpoint of the game answers anything but `errors.cardGameOff`.
- After a rename, the heading, the browser tab, the tile and the navigation all show the new name.
- Leaving the page restores the browser tab's usual title.

## Verification

- API tests for the section: rights, version, default, both values.
- A test that calls every player endpoint of the game with the switch off.
- Web client tests for the name in each place, and for a rename while the page is open.
- Storybook stories: game closed, long name, both languages, phone width.
