# SPEC-74: Starfaring rules engine

Status: proposed, waiting for the user's approval.

## Purpose and scope

The server plays Starfaring by the rules in [`starfaring-rules.md`](assets/starfaring-rules.md), for two players. This specification covers the deck, the moves, the bets, the dice, the ranking of hands and the end of a match. It has no screen and no API: [SPEC-77](SPEC-77-starfaring-player-codes-and-matches.md) uses it.

The rules file decides. This document says only what two players and a computer need beyond it. If the two disagree about a rule, stop and ask the user.

## Dependencies

- [`starfaring-rules.md`](assets/starfaring-rules.md).
- The layers of [the backend structure](../../architecture/backend-ddd-structure.md): the engine is domain code and depends on nothing else.

## Terms

| Term | Meaning |
|---|---|
| **Match** | Everything two players play from the first ante until one of them stops |
| **Game** | One deal: ante, three rounds, showdown |
| **Round** | A turn phase, a betting phase and a nav dice phase |
| **Total** | The sum of the signed values of a hand |
| **Dealer** | The player who holds the deck. The other player always acts first. |

## The deck

- 62 game cards: +1 to +10 and −1 to −10 in three Courses each, and two cards worth 0.
- Each card has a fixed **key**, listed in [SPEC-75](SPEC-75-starfaring-cards-and-names.md#card-keys). The engine knows key, value and Course, never names or pictures.
- Shuffles and dice use a cryptographically secure random generator.
- The engine receives random results as input and records them in its events. Replaying the events of a match gives the same match and rolls nothing again.

## Rule options

The inviting player chooses them, and they stay fixed for the match.

| Option | Lantern Rock Station | Meridian Sky Casino |
|---|---|---|
| Anchor Card | optional | always, part of the rules |
| Free Passage | optional | optional |
| Toll Route: each price 0–10 credits | optional | optional, gaining only unless Salvagers is on |
| Blind Jump | optional | optional |
| Survey Draw | optional | already the rule |
| Salvagers | already the rule (swap) | optional |
| Airlock | optional | already the rule |
| Frostline Lodge Rules | optional, turns Absolute Value on | not offered |
| Absolute Value | optional | optional |
| Double Sunrise | optional | optional |
| First Captain | optional | optional |
| Hands marked ◆ | not used | optional, on by default |
| Unlimited raises | optional | optional |

These cannot be combined:

- Free Passage with Toll Route.
- Blind Jump with Survey Draw.

The engine refuses a forbidden combination, whatever the client sent.

## A match

1. Each player starts with **20 credits**. They are counters that exist only in the match.
2. The first dealer is random. With **First Captain**, one die decides instead: the inviting player has the hollow symbols (gate, lantern, arrow) and the invited player the divided ones (cargo, sunrise, wing).
3. A game is played. The other player deals the next one.
4. The match ends when a player cannot pay the next ante, or leaves.

At the end, whoever has more credits wins the match. Equal credits are a draw.

| What happens to the Star Pot | When |
|---|---|
| The winner takes it | The winning hand counts as zero |
| It stays for the next game | The winning hand is a Drift, or a player folded |
| It is split equally; an odd credit goes to the winner of the last game | The match ends because a player cannot pay |
| The player who stays takes it, with the Game Pot | The other player leaves |

## A game

### Lantern Rock Station

1. Each player pays 1 credit into the Game Pot and 2 into the Star Pot.
2. Two cards each, dealt in turn, the player who is not the dealer first. With **Anchor Card**, one more each, face up.
3. The top card of the draw pile is turned over to start the discard pile.
4. Three rounds: turns, bets, dice. The dice are rolled in the third round too.
5. Showdown.

### Meridian Sky Casino

1. Each player pays 2 credits into the Game Pot and 1 into the Star Pot.
2. Two cards each, dealt one at a time. No discard pile is started.
3. One extra betting phase.
4. One anchor card each, face up.
5. Three rounds, then the showdown.

## Turn phase

| Move | Lantern Rock Station | Meridian Sky Casino |
|---|---|---|
| **Stand** | always | always |
| **Gain**, draw first | 1 credit; then keep the card or discard it | 2 credits; then discard it, or put it in place of the anchor card or of a hand card |
| **Gain**, discard first | 1 credit; choose a card to discard, then draw and keep | only with Blind Jump |
| **Swap** | 2 credits; take the top discard, then discard a different card | only with Salvagers: 2 credits, one hand card changes place with the top discard; never the anchor card |

- **Blind Jump** removes the choice to discard after drawing. Under Lantern Rock Station the player gains and keeps, or discards first. Under Meridian Sky Casino the player first chooses which card to discard, the anchor card included.
- **Survey Draw** removes discarding first, and lets the player keep the new card and discard another.
- A drawn card that waits for a choice is a state of the match. The player cannot go back, and the credit stays paid.
- A Lantern Rock Station hand never ends a turn with more than **five** cards, the anchor card included. With five, a gain must include a discard.
- An anchor card under Lantern Rock Station can also be replaced by the gained card, as in the Meridian Sky Casino.
- A player who cannot pay a move is not offered it.
- With an empty discard pile, no swap is offered.

## Betting phase

- The player who is not the dealer starts. Moves: check, bet, call, raise, fold, all-in.
- Bets and raises are whole credits, at least 1.
- At most **three raises** in a phase, unless Unlimited raises was chosen. The opening bet is not a raise.
- The phase ends when both checked, or both have paid the same.
- **All-in.** A player who cannot pay a call may put in all they have. The part of the other bet that is not matched goes back to its owner, so two players never need a side pot.
- Once a player is all-in, the later betting phases of the game are skipped. Turns and dice go on. A player with no credits left can only make free moves.
- **Fold.** The game ends at once. The folded hand goes to the discard pile unseen, and the other player takes the Game Pot without showing theirs.

## Nav dice phase

The dealer rolls two dice with the faces gate, lantern, arrow, cargo, sunrise and wing.

| Roll | Lantern Rock Station | Meridian Sky Casino |
|---|---|---|
| Different | The round ends | The round ends |
| Same | Hands are revealed, discarded and dealt again with as many cards | The same, two cards each |
| Same, anchor cards on the table | Anchor cards stay | Anchor cards stay |
| Two arrows | Anchor cards are replaced too | Anchor cards are replaced too |
| Two sunrises, with **Double Sunrise** | No new hands; each player takes one free card | The same |

- New hands come from the draw pile, without a shuffle. Lantern Rock Station gives a player all their cards before the next player; Meridian Sky Casino deals one at a time.
- Under Lantern Rock Station the next card of the draw pile is then turned over onto the discard pile.
- **Double Sunrise**, the player who is not the dealer first: keep the card, discard it, or keep it and discard another. With five cards (three under Meridian Sky Casino), keeping it requires a discard.
- When the draw pile is empty and a card is needed, the discard pile is shuffled into a new draw pile. Under Lantern Rock Station its top card is then turned over. Cards in hands and anchor cards are never shuffled in.

## Showdown

Hands are compared by rank, best first. A hand takes the first line it fits.

| Rank | Lantern Rock Station | Fits when |
|---:|---|---|
| 1 | Twin Singularity | Exactly the two zero cards |
| 2 | Grand Equilibrium | A zero card, +10, +10, −10, −10 |
| 3 | Convoy | A zero card and two +n, two −n, n not 10 |
| 4 | Prime Equilibrium | Exactly a zero card, +10, −10 |
| 5 | Slingshot | Exactly a zero card, +n, −n, n not 10 |
| 6 | Full Orbit | Three equal cards of one sign, two equal of the other, total 0 |
| 7 | Formation | Exactly two +n and two −n |
| 8 | Countdown | +1 +2 +3 +4 −10, or −1 −2 −3 −4 +10 |
| 9 | Long Haul | Exactly four cards with four values in a row, signs ignored, no zero card, total 0 |
| 10 | Meteor Shower | Three cards of one value, signs ignored, and one or two others, total 0 |
| 11 | Binary Stars | Two pairs, signs ignored, with or without a fifth card, total 0 |
| 12 | Equilibrium | Any other total of 0 |
| 13 | Drift | Everything else |

| Rank | Meridian Sky Casino | Fits when |
|---:|---|---|
| 1 | Stargazer's Row | A zero card, +2, +3; counts as zero |
| 2 | Prime Equilibrium | A zero card, +10, −10 |
| 3 | Slingshot | A zero card, +n, −n, n not 10 |
| 4 | Short Hop ◆ | +1 +2 −3, or −1 −2 +3 |
| 5 | Pair and Moon ◆ | Two equal cards and one that is not a zero card, total 0 |
| 6 | Equilibrium | Any other total of 0 |
| 7 | Drift | Everything else |

With **Frostline Lodge Rules**, Grand Equilibrium, Long Haul and Countdown come first, in that order. The others follow in their usual order.

Cases the rules leave open:

| Hand | Result |
|---|---|
| Two zero cards and a pair, such as 0 0 +5 −5 | Binary Stars |
| Three equal cards and one of the same value and other sign, such as +3 +3 +3 −3 −6 | Meteor Shower |
| A zero card with four cards in a row that total zero | Equilibrium |
| A zero card, a pair and other cards that fit no line above | Equilibrium |

### Ties

Two hands of the same rank are compared in this order. For named hands the rules give no order, so the one of Equilibrium is used.

| Step | Equilibrium and named hands | Drift |
|---:|---|---|
| 1 | most cards | total nearest to zero |
| 2 | highest total of the positive cards | positive total beats negative |
| 3 | highest single positive card | most cards |
| 4 | | highest total of the positive cards |
| 5 | | highest single positive card |

- **Absolute Value** replaces the last step with the highest single card, sign ignored.
- Still tied: **Single Blind Draw**. Each player gets one card from the draw pile. The nearest to zero wins, and a positive card beats the same negative one. It repeats until someone wins. The drawn cards never change the rank of the hand.

## Acceptance criteria

- Every rule in `starfaring-rules.md` that can apply to two players is played, or is named in this document as different.
- Every picture of a hand in the ranking lists of `starfaring-rules.md` gets the name written above it.
- Credits are never made or lost: both players and both pots always add up to 40.
- Only legal moves are offered, and an illegal one is refused without changing the match.
- The same events always replay to the same state.

## Verification

- Unit tests for each move, each option and each refused combination, under both rule sets.
- Table tests for each line of both rankings, each open case above, each tie step and Frostline.
- A property test plays thousands of random legal matches. In each state it checks the 40 credits, the 62 different cards, the hand limits, and that a move is always possible.
- A replay test for whole matches, a reshuffle and a repeated blind draw included.
