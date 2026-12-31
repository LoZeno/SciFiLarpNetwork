# SPEC-79: Starfaring rules panel

Status: proposed, waiting for the user's approval.

## Purpose and scope

A panel on the game page shows the rules, one page at a time. A player can open it before and during a match.

## Dependencies

- The text of [`starfaring-rules.md`](assets/starfaring-rules.md).
- [SPEC-75](SPEC-75-starfaring-cards-and-names.md) for names, words and pictures.
- [SPEC-76](SPEC-76-starfaring-switch-and-player-page.md) for the page.
- The panels of [SPEC-58](../SPEC-58-web-client-layout-and-navigation.md).

## The panel

- **Rules** (Italian: **Regole**) opens and closes it. It is closed at first.
- On a phone it opens in front of the table and closes with its own button. On a wide screen it opens beside the table, which stays usable.
- **Previous page** (**Pagina precedente**) and **Next page** (**Pagina successiva**), with **Page 3 of 9** (**Pagina 3 di 9**) between them. The first and last page disable the button that leads nowhere.
- A list of the pages leads straight to one.
- Left and right arrow keys turn the page while the focus is in the panel.
- Opening it again shows the page last read. This is kept on the device while the character is signed in.
- Turning a page puts the reader at its top, and its title is announced.
- A long page scrolls inside the panel, never sideways.
- Reading does not stop the clock of a match. While the panel covers the table, it shows the seconds left and a notice when it is the player's turn.

## The pages

The text is divided by subject, not by length, so a page is the same on every screen.

| Page | Content |
|---:|---|
| 1 | The deck, and the aim of the game |
| 2 | Setup: ante and deal, with the picture of the table |
| 3 | Turn phase: stand, gain, swap |
| 4 | Betting phase and all-in |
| 5 | Nav dice phase and showdown |
| 6 | Lantern Rock Station: hands 1 to 7 |
| 7 | Lantern Rock Station: hands 8 to 13, ties and Single Blind Draw |
| 8 | Meridian Sky Casino: what changes, and its hands |
| 9 | House rules |

- The two “Notes on …” sections of the rules file are left out: they explain where the rules come from, not how to play.
- Page 1 begins with a short box on playing here: two players, 20 credits each, the time for a decision, and what a fold does. It follows SPEC-74 and SPEC-77.
- During a match, a line at the top names the rule set and the house rules in use, and the pages of the other rule set are marked **Not used in this match** (**Non usata in questa partita**).

## The text

- It is shipped with the application in English and Italian, and follows the player's language. The Italian is a full translation.
- Names and changeable words are placeholders, filled with those of SPEC-75. The sentences are written so that a word of any gender or number fits: no article or adjective depends on a placeholder.
- Pictures in the text are the current card pictures, dice and names. Their text for screen readers is the card's name and value.
- The server sends the filled text as content blocks, not HTML. A custom name is always plain text.
- Game masters change words, not the rules text.

## API

`GET /api/v1/device/card-game/rules` answers all the pages in the language of the request. It needs a character session and the switch of SPEC-76. The page reads it when the panel is first opened, and again when the theme changes.

## Acceptance criteria

- Every rule of `starfaring-rules.md`, notes excepted, is on a page in both languages.
- The panel opens, closes and turns pages with a mouse, a finger and a keyboard.
- After game masters rename the game, a card or a word, no old name is left in the rules.
- A match can go on while the panel is open, and the player is told when it is their turn.

## Verification

- A test that both languages have the same pages, the same hands and the same placeholders, and that every placeholder is known.
- A test that replaces every word of SPEC-75 and finds no default word left, in both languages.
- A test that a name such as `<b>x</b>` appears as written.
- Component tests for the buttons, the first and last page, the remembered page and the notice of a turn.
- Storybook stories for a phone and a wide screen, in both languages.
