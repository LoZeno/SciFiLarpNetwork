# SPEC-78: Starfaring table and animations

Status: proposed, waiting for the user's approval.

## Purpose and scope

The page shows the deck, both hands and the table, and animates what happens: cards drawn, played and discarded, dice rolled, credits moved.

## Dependencies

- [SPEC-77](SPEC-77-starfaring-player-codes-and-matches.md) for the match, its legal moves and its steps.
- [SPEC-75](SPEC-75-starfaring-cards-and-names.md) for pictures and names.
- [Screens, panels and motion](../../architecture/react-web-client.md#screens-panels-and-motion) and [Sci-fi HUD look](../../architecture/react-web-client.md#sci-fi-hud-look).

## The table

The same order on every screen, the other player at the top:

| Area | Shows |
|---|---|
| Other player | name, credits, dealer mark, whose turn it is, hand face down |
| Their table | anchor card; their hand once revealed; their bet in this phase |
| Middle | draw pile with its number of cards, discard pile with its top card face up, Game Pot, Star Pot, nav dice |
| Own table | the same as theirs |
| Own hand | cards face up, total, name of the hand so far |
| Moves | the legal moves, with prices, and the seconds left |
| Log | what happened, in words, newest first, folded on a phone |

- Hands stay in hand while a game is played, and go to the table when they are revealed. Under the rules, only the anchor card lies on the table before that.
- It also shows the round (1–3) and the phase.
- It fits a phone held upright, 360 × 640, without scrolling sideways. The own hand and the moves are always in view; cards overlap when there are many.
- Wider screens use the same order with larger cards and the log beside the table.

### Cards

- A card is its picture, 3:4, in an `<img>`.
- The signed value is also drawn by the page in a corner, in the page's own text. So a game master's picture without a number can still be played, and small cards stay readable.
- The sign is shown by **+** or **−**, never by colour alone.
- Pressing a card enlarges it with its name.
- If a picture cannot be loaded, the card shows its value and name.

### Choosing

- A move that needs a card first asks for it: the cards that can be chosen are raised, the others dimmed. The choice is confirmed with a button, so a slip costs nothing.
- A drawn card is shown large beside the hand with its choices, such as **Keep** (**Tieni**) and **Discard** (**Scarta**).
- Bets use a field with − and + and the limits of the action.
- Everything can be done with a keyboard, a finger or a mouse. Dragging is not needed anywhere.

## Animations

| Event | Animation | About |
|---|---|---:|
| Shuffle | the draw pile splits and closes twice | 600 ms |
| Deal | each card flies from the draw pile to its hand, one after another | 250 ms each |
| Own card arrives | it turns over in the hand | 250 ms |
| Start of the discard pile | the top card turns over and slides beside | 350 ms |
| Gain | draw pile to hand, or to the large drawn card | 350 ms |
| Discard | hand to discard pile, turning face up | 350 ms |
| Swap | discard pile to hand, then the discarded card back | 700 ms |
| Anchor card | dealt or replaced face up on the table | 350 ms |
| Reveal | hand to table, turning over one by one | 200 ms each |
| New hands | reveal, sweep to the discard pile, deal | as its parts |
| Fold | the hand closes face down and slides to the discard pile | 400 ms |
| Empty draw pile | the discard pile turns over and shuffles | 700 ms |
| Ante, bet, call, raise | credits fly to their pot, and the numbers count | 400 ms |
| Dice | both tumble and stop on their faces; equal faces flash | 1,000 ms |
| Single Blind Draw | one card each to the table, turned over together | 600 ms |
| Win | the winning hand glows with its name; the pots fly to the winner | 1,200 ms |
| Turn change | the active side lights up | 200 ms |

The other player's moves are animated the same way, with hidden cards face down.

### Rules of the animations

- They play the `steps` of SPEC-77 in order. When the last one ends, the page shows the match as the server sent it. An animation never decides what is on the table.
- Steps the player has already seen are not played again after a reload.
- When many steps wait, such as after a lost connection, only those of the last move are played.
- Moves can be pressed as soon as the player's turn is reached. **A press anywhere on the table skips to the end** of what is playing.
- The time for a decision starts at the server, so the opponent's steps shorten in proportion when together they last more than 4 seconds.
- Only `transform`, `opacity`, `clip-path` and `brightness` are animated, always through `animate` and after `canAnimate`. No package is added.
- With reduced motion, nothing moves: the end state appears at once, changed parts are marked for a moment, and the log says what happened.
- A hidden card's face is not in the page at all until it is revealed. A turning card gets its face only then.
- All pictures of the deck are loaded before the first deal, with a loading sign, so none arrives halfway.

## For everyone

- Each card is announced with its name and value, and a hidden one as **Face-down card** (**Carta coperta**).
- Each step is announced once in a polite live region with the words of the log. The player's turn and the last 15 seconds are announced too.
- The focus stays in the moves after each move, and goes to the drawn card's choices when there are any.
- Colours come from the network's theme. Text keeps the contrast the theme check requires, also over game masters' pictures.

## Acceptance criteria

- Draw pile, discard pile, both hands, both tables, both pots and the dice are visible at any time in a match.
- Every event in the table above is animated for both players.
- With animations skipped, reduced or not supported, the same match can be played with the same information.
- A whole match can be played with only a keyboard, and with a screen reader.
- On a phone 360 px wide nothing needed for a move is outside the screen.

## Verification

- Storybook stories for each phase, for hands of 2 to 5 cards, both rule sets, a showdown, a fold and long custom names, on phone and computer widths.
- Component tests that steps lead to the state the server sent, are skipped on a press, and are not repeated after a reload.
- A test that a hidden card's face never reaches the page.
- Accessibility checks as for the other pages.
- By hand in a browser: every animation, on a mid-range phone, with and without reduced motion.
