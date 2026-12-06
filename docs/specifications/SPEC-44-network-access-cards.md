# SPEC-44: Network access cards

## Purpose and scope

A **network access card** is a printed in-game identity card that a character uses to sign in to the networks it may use ([SPEC-43](SPEC-43-network-sign-in.md)). It carries an **access code**, as a QR code and as text. Each event gets new codes, so a card thrown away after one event is useless at the next.

The legacy application signed characters in by scanning the character card's permanent, public QR code. The character card keeps its public QR identifier ([MANAGER-01](legacy-features/manager-tabs/MANAGER-01-players-characters.md)), which is never a sign-in secret; the access card is the only card that holds one.

This specification covers access codes, printing access cards from the Management application, and their card template. Signing in with an access card is part of [SPEC-43](SPEC-43-network-sign-in.md); creating a username and password with an access code is [SPEC-45](SPEC-45-sign-in-credentials.md).

Requested by the user on 2026-12-06, during the backlog grooming after Phase D. Together with SPEC-43 and SPEC-45, it replaces [WEBFORM-31](legacy-features/webforms/WEBFORM-31-qr-login-prototype.md).

## Dependencies

- Events, days, and registrations of [MANAGER-03](legacy-features/manager-tabs/MANAGER-03-events.md), and characters of [MANAGER-01](legacy-features/manager-tabs/MANAGER-01-players-characters.md).
- Card rendering of [MANAGER-13](legacy-features/manager-tabs/MANAGER-13-character-cards.md) and card templates of [SPEC-29](SPEC-29-card-templates.md).
- Administrator authorization of [SPEC-25](SPEC-25-administrator-authentication-authorization.md).

## Product model

Approved with the user on 2026-12-06.

### Access codes

- A character has at most one valid access code per event.
- A code is 12 characters from an alphabet without look-alike characters (no `0`/`O`, no `1`/`I`), shown in three groups of four, for example `K7QM-3XRP-W9TD`. Codes are made by a cryptographically secure random generator. Input is accepted in upper or lower case, with or without the hyphens.
- A code works only on the game days of its event, and only when the [SPEC-43](SPEC-43-network-sign-in.md) sign-in rules allow the character.
- The server keeps only a hash of each code, never the code itself, and never in event payloads, logs, URLs, or API representations. Nobody can read a code back after it is printed.
- Whoever holds a card can sign in as its character until its code is replaced. That is part of the game: stealing an access card steals a network identity. The code is not a real-world security control.

### Printing

- Printing a character's access card makes a new code for that character and event, and the previous code for that event stops working at once. Reprinting is how a lost or stolen card is replaced.
- Only administrators can print access cards, because printing changes codes. Readers can preview them with a sample code.
- The Events screen offers **Print access cards** next to the character cards ([MANAGER-03](legacy-features/manager-tabs/MANAGER-03-events.md)): for every character registered on one selected day, on the whole event, or for chosen characters. The confirmation warns that the cards already printed for those characters at this event stop working.
- A print request holds at most 200 cards, like character cards.
- The new codes are recorded as event-sourced changes attributed to the administrator, without the codes or their hashes.

### Card content and layout

- Front only: the character's running number, title, and name; the event's name; the validity dates (the character's first and last registered day of the event); the access code as a QR image; and the access code as text under it.
- The card has the character card's size (105 × 74.25 mm). An A4 page holds eight cards in a 4 × 2 grid, with thin cut lines.
- Text that does not fit shrinks, then is cut with "…", as on character cards. Labels are localized in the requested language; user content is printed as entered.

### Template

- Access cards are a card kind of their own, with a default Typst template embedded in the backend and an uploadable template following the [SPEC-29](SPEC-29-card-templates.md) rules. The **Card templates** screen lists **Access cards** with the other kinds.
- The card data and labels are documented for template authors, like the character card data.

## Acceptance criteria

- Administrators can print access cards for one day, a whole event, or chosen characters; each print makes new codes and voids the previous codes of those characters for that event, after a confirmation that says so.
- Readers can preview access cards with a sample code and cannot print them.
- Codes follow the format above, are accepted in any case with or without hyphens, and work only on their event's game days.
- No code or code hash appears in events, logs, URLs, or API responses; only the printed card shows the code.
- The card shows the content above, in the layout above, with English and Italian labels.
- Administrators can upload, check, preview, download, and reset the access-card template under the SPEC-29 rules.
- Unknown characters, an empty selection, more than 200 cards, a rendering failure, and persistence failures give clear, localized errors.
- Card generation works offline on every supported platform.

## Verification

- xUnit tests cover the code format and alphabet, case- and hyphen-insensitive input, hashing, replacement of the previous code, the game-day limit, the 200-card limit, and that no code reaches an event payload.
- Integration tests render real access-card PDFs with the bundled Typst and check their text and page count, and cover the uploadable template under the SPEC-29 rules.
- API tests verify that only administrators print, readers preview with a sample code, and no code appears in responses.
- Management-client tests cover printing from the Events screen for a day, the whole event, and chosen characters, the warning confirmation, preview, the template screen entry, and English and Italian labels.
