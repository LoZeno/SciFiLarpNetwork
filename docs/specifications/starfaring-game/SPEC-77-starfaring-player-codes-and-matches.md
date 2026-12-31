# SPEC-77: Starfaring player's codes and matches

Status: proposed, waiting for the user's approval.

## Purpose and scope

A player joins another by typing that player's code. Both must be signed in to the same network. This specification covers the code, the invitation, the match while it is played, and what each player may know.

## Dependencies

- [SPEC-74](SPEC-74-starfaring-rules-engine.md) plays the rules.
- [SPEC-76](SPEC-76-starfaring-switch-and-player-page.md) gives the page and the switch.
- [Network sign-in](../../architecture/network-sign-in.md): a character session belongs to one network and one device.
- The one live connection of the player's device ([WEBFORM-33](../legacy-features/webforms/WEBFORM-33-messages.md)).

## The player's code

- It is shown at the top of the page: **Your player's code** (Italian: **Il tuo codice giocatore**), with a **Copy** button (**Copia**).
- Eight letters and digits in two groups, such as `7KQM-3XFA`, made with the existing `GroupedCodeText`. Case, spaces and hyphens do not matter when typing.
- Each character has one. It is made the first time the character opens the page, is unique, and never changes.
- It is not a secret and opens nothing: it only lets someone send an invitation. It is a new code, never the character's QR identifier or access code, so sharing it gives neither away.

## Joining a player

1. A player types the other's code under **Join a player** (**Unisciti a un giocatore**) and chooses the rules.
2. The other player sees the invitation, with the character's name and the chosen rules, and presses **Accept** (**Accetta**) or **Decline** (**Rifiuta**).
3. On acceptance the match starts for both.

| Rule | Value |
|---|---|
| Rules offered | The rule set and house rules of SPEC-74. Lantern Rock Station without house rules is chosen at first; then the page remembers the last choice on the device. |
| Life of an invitation | 2 minutes |
| At one time | One sent invitation for each character, and one match |
| Received invitations | Several can wait; accepting one declines the others |
| Withdrawing | The sender can, until it is accepted |

An invitation also shows in the notice of the top bar on the other pages, with a link to the game. It never opens the page by itself.

If two players invite each other, the second invitation is refused, and the answer points to the one already waiting.

## Same network

- Both characters need a live character session **on the same network** when the invitation is sent and when it is accepted.
- Every command compares the network of the session with the network of the match. A match can be read and played only from its own network.
- A character whose session has ended, or who signed in to another network, is absent. The deadlines below go on. If they come back to the same network in time, on any registered device, they find the match as it was.
- When the game day ends, sessions end, and the match ends without a winner.

## Refusals

One answer covers every reason that would tell something about the other player.

| Code | When | English | Italian |
|---|---|---|---|
| `errors.playerCodeUnknown` | No character has this code | No player has this code. | Nessun giocatore ha questo codice. |
| `errors.playerCodeOwn` | It is the player's own | This is your own code. | Questo è il tuo codice. |
| `errors.playerNotAvailable` | Not signed in, on another network, or already in a match | This player is not available on this network now. | Questo giocatore non è disponibile su questa rete ora. |
| `errors.tooManyPlayerCodes` | More than 10 invitations or wrong codes in a minute | Too many tries. Wait {0} seconds. | Troppi tentativi. Attendi {0} secondi. |
| `errors.invitationClosed` | It expired, or was withdrawn or declined | This invitation is no longer open. | Questo invito non è più aperto. |
| `errors.matchMoveRefused` | The move is not legal now | This move is not possible now. | Questa mossa non è possibile ora. |

After a decline, the same sender cannot invite the same player again for 1 minute.

## The match

### Time

- A player has **90 seconds** for each decision. The deadline is the server's, and the page shows the seconds left.
- When it passes, the server makes the mildest move:

| Decision | Move made |
|---|---|
| Turn | stand |
| A drawn card that waits | keep it if allowed, otherwise discard it |
| A taken discard that waits for a discard | discard the highest other card, sign ignored; the first in the hand if equal |
| Betting, nothing to pay | check |
| Betting, something to pay | fold |
| Ready for the next game | ready |

- Two missed decisions in a row by the same player count as leaving. Any move of their own resets the count.
- A background sweep applies deadlines when nobody reads the match. After a server restart, each open deadline starts again in full.

### Between games

After a showdown both players press **Next game** (**Prossima mano**), or the deadline does it. **Leave the match** (**Lascia la partita**) is always possible and asks first. Leaving ends the match under the rules of SPEC-74.

### Commands

- Each command carries a request id and the version of the match the player saw. The same request sent twice has one effect and one answer. An outdated version answers `errors.staleVersion` and the page reads the match again.
- The server decides everything: shuffles, dice, legal moves, results. The client only sends which move was pressed.

## What each player may know

| Information | Sent to the player |
|---|---|
| Own cards | face, value, name |
| Other player's hand | the number of cards, with a meaningless key for each |
| Anchor cards, and the top of the discard pile | face |
| Draw pile, and the rest of the discard pile | the number of cards |
| A hand revealed by the dice or at a showdown | face, to both |
| A folded hand | that it was folded, never the cards |

The key of a hidden card is new each time it is hidden, so a card cannot be followed. The order of the draw pile is never sent, logged, or shown to administrators in the application.

## Persistence

- One event stream for each match, with the results of every shuffle and roll. One seat document for each character, for its code, its invitation and its match; this is what allows only one match at a time.
- Commands that touch two characters lock both seats in id order.
- A finished match is kept until the end of its event, so that its last screen can be read, then deleted. The code is kept.

## API

| Call | Does |
|---|---|
| `GET /api/v1/device/card-game` | Name, own code, rules on offer, invitations, link to the match |
| `POST /api/v1/device/card-game/invitations` | Invites: code and rules |
| `POST /api/v1/device/card-game/invitations/{id}/acceptance` | Accepts |
| `DELETE /api/v1/device/card-game/invitations/{id}` | Declines or withdraws |
| `GET /api/v1/device/card-game/match?since={step}` | The match as this player may see it, with the steps since then |
| `POST /api/v1/device/card-game/match/moves` | One move |
| `DELETE /api/v1/device/card-game/match` | Leaves |

- Responses are Siren entities. Their actions are exactly the moves that are legal for this player now, with their prices and limits. The client offers nothing else.
- `steps` is an ordered list of what happened, for the animations of [SPEC-78](SPEC-78-starfaring-table-and-animations.md). It follows the same table of what a player may know.
- A new bare live signal, `gameChanged`, goes to the two characters on their network when an invitation or a match changes, and to everyone when the switch or the theme changes. It carries nothing; the page reads again.

## Acceptance criteria

- Two characters on the same network can find each other by code and play a whole match.
- Two characters on different networks cannot, whichever of them tries, and the answer does not say why.
- A player who changes network during a match can no longer read it or play.
- No response, live signal or log contains a card its reader may not know.
- A lost connection, a repeated request and a reload never lose or repeat a move.
- A match ends in every case: a player leaves, stops answering, signs out, or the game is switched off.

## Verification

- API tests with two sessions for each refusal, for both networks, and for a session that moves to another network.
- A test that reads every response of random matches as each player, and looks for cards that player may not know.
- Tests at the same moment: two accepts, accept and withdraw, two moves, move and deadline.
- Tests with a fake clock for expiry, deadlines, two misses and a restart.
- A check by hand with two phones on one network, one of them losing Wi-Fi.
