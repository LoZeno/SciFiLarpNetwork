# Starfaring card game

Starfaring is a card game that two players play against each other on the web application, while signed in to the same network. Game masters can switch it on or off, rename it and change its cards to suit their setting.

Requested by the user on 2026-12-31. **These specifications are proposals.** The requirements in the table below come from the user; how each one is met waits for the user's approval. Until then no work starts, as the [Future work](../SPEC-22-implementation-order.md#future-work) section says.

## Specifications

| Specification | Subject | Needs |
|---|---|---|
| [SPEC-74](SPEC-74-starfaring-rules-engine.md) | The rules, played by the server | nothing |
| [SPEC-75](SPEC-75-starfaring-cards-and-names.md) | Default cards, and the Management page for names and pictures | nothing |
| [SPEC-76](SPEC-76-starfaring-switch-and-player-page.md) | The switch in Game settings, and the player page with its name | SPEC-75 |
| [SPEC-77](SPEC-77-starfaring-player-codes-and-matches.md) | Player's codes, invitations and matches | SPEC-74, SPEC-76 |
| [SPEC-78](SPEC-78-starfaring-table-and-animations.md) | The game table and its animations | SPEC-75, SPEC-77 |
| [SPEC-79](SPEC-79-starfaring-rules-panel.md) | The rules panel | SPEC-75, SPEC-76; opens beside the table of SPEC-78 |

Build them in number order. SPEC-74 and SPEC-75 can go in parallel.

## Where each requirement is

| Requirement | Specification |
|---|---|
| The default card pictures are the vector ones made for the game | SPEC-75 |
| A Management page renames each card, changes its picture, and changes the name of the game | SPEC-75 |
| A player joins another with a player's code, shown at the top of the page | SPEC-77 |
| A Game settings switch turns the game on or off | SPEC-76 |
| The page's title follows the name of the game | SPEC-76 |
| Both players must be signed in to the same network | SPEC-77 |
| The deck, the hand and the table of each player are shown | SPEC-78 |
| Cards and dice are animated | SPEC-78 |
| A collapsible panel shows the rules in pages | SPEC-79 |
| The rules are those of `starfaring-rules.md` | SPEC-74 |

## Assets

| File | Content |
|---|---|
| [`assets/starfaring-rules.md`](assets/starfaring-rules.md) | The rules. SPEC-74 plays them and SPEC-79 shows them. |
| [`assets/cards/`](assets/cards) | 62 card faces and `card-back.svg`, 420 × 560 |
| [`assets/dice/`](assets/dice) | The six faces of a nav die |
| [`assets/table-layout.svg`](assets/table-layout.svg) | The picture of the table in the rules |

## Choices to confirm

Each one is written into its specification as proposed.

| Choice | Proposed | Specification |
|---|---|---|
| Rule sets in the first delivery | Both, and every house rule that fits; Lantern Rock Station is built first | SPEC-74 |
| Credits | Counters for one match, 20 for each player; never money of the character | SPEC-74 |
| A fold | Ends the game; the other player takes the Game Pot and the Star Pot stays | SPEC-74 |
| Star Pot left when the match ends | Split equally | SPEC-74 |
| Switch | Off by default, like the other switches | SPEC-76 |
| Who can play | Every character on every network | SPEC-76 |
| Renaming hands and other words of the rules | Included, although only cards and the game were asked for: otherwise the rules would mix two settings | SPEC-75 |
| Custom names | One text for both languages | SPEC-75 |
| SVG pictures | Allowed for game cards only, after a strict check | SPEC-75 |
| Name shown to the other player | The character's name | SPEC-77 |
| Time to decide | 90 seconds; two misses in a row leave the match | SPEC-77 |

## Out of scope

- More than two players, spectators, chat, tournaments and a computer opponent.
- Any link with [Galactic banking](../SPEC-22-implementation-order.md#future-work).
- Match history or statistics for game masters.
- New rules made by game masters. They change names and pictures, never card values or ranking.

## Documents to change during implementation

- [Domain language and scope](../../architecture/domain-language-and-scope.md): the card game, and the terms **game card**, **player's code**, **match** and **game**. Always say *game card* where a printed card could be meant.
- [Network sign-in](../../architecture/network-sign-in.md): the new character feature.
- [Backend API](../../architecture/backend-api.md), [web client](../../architecture/react-web-client.md) and [Management application](../../architecture/avalonia-management-app.md).
- The wiki, in English and Italian, for players and game masters.
- One numbered row for each specification in [SPEC-22](../SPEC-22-implementation-order.md), once approved.
