# SPEC-44: Network access cards

> **Changed on 2026-12-26 (Phase G grooming):** an access code also says who a hacker is at the **Hacking access** of any network the device is registered for, by the checks of [SPEC-68](SPEC-68-network-breach.md), even when the character does not have that network. It never signs its owner in there.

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

- Front: the character's running number, title, and name; the event's name; the validity dates (the character's first and last registered day of the event); and the access code as a QR image.
- Back: the access code as text, so that nobody can read it while the player holds the QR code up to a webcam (changed on 2026-12-17; it was on the front, under the QR code).
- The card has the character card's size (105 × 74.25 mm). An A4 page holds four cards, one per row, front on the left and back on the right, with thin cut lines.
- Text that does not fit shrinks, then is cut with "…", as on character cards. Labels are localized in the requested language; user content is printed as entered.

### Template

- Access cards are a card kind of their own, with a default Typst template embedded in the backend and an uploadable template following the [SPEC-29](SPEC-29-card-templates.md) rules. The **Card templates** screen lists **Access cards** with the other kinds.
- The card data and labels are documented for template authors, like the character card data.

## Decisions

Approved with the user on 2026-12-11:

- **Choosing characters.** Under the participants list, administrators get **Print access cards…** (Italian: **Stampa tessere di accesso…**). It opens a dialog listing the characters shown (the selected day, or every day), all ticked, with one button that ticks or clears them all. The dialog shows the warning: "New access codes are made for these characters. The access cards already printed for them at this event stop working." (Italian: "Vengono creati nuovi codici di accesso per questi personaggi. Le tessere di accesso già stampate per loro a questo evento smettono di funzionare.")
- **Saving.** **Print** asks where to save the PDF before any code changes; cancelling changes nothing.
- **Preview.** **Preview access cards** (Italian: **Anteprima tessere di accesso**), for readers and administrators, opens the cards of the characters shown in the PDF viewer, with the sample code `XXXX-XXXX-XXXX`. The generator never issues that code.
- **Event status.** Access cards can be printed for Open, Closed, and archived events, because sign-in ignores the event status (SPEC-43).
- **Errors.** Unknown characters give `errors.unknownCharacters` with their identifiers, as for character cards; a character not registered for the event gives `errors.notRegistered`; an empty selection gives `errors.noCharactersSelected`; more than 200 cards give `errors.tooManyCharacters`; a rendering failure gives `errors.cardRenderingFailed`; a print racing another print for the same character gives `errors.concurrentChange`; a database failure gives `errors.accessCardsNotSaved`.
- **Alphabet.** `23456789ABCDEFGHJKMNPQRSTUVWXYZ`, as for registration codes ([SPEC-42](SPEC-42-management-registered-devices.md)); it also leaves out `L`.
- **QR content.** The code as printed, in upper case with hyphens.
- **Order of work.** The backend makes the new codes, renders the PDF, and only then saves the codes. If rendering fails, nothing is saved and the cards already printed keep working.
- **Code check.** The backend can find the character and event of a code for a given game day; the code must be the character's current code for that event, and the game day one of the event's days. Working out the current game day stays in SPEC-43.
- **Hash.** SHA-256, as for registration codes; the code is not a real-world security control.
- **Default card.** The event's name at the top; then the character's running number, title, and name; "Valid" (Italian: "Valida") with the first and last registered day; the QR code; and on the back the code in a fixed-width font, labelled "Access code" (Italian: "Codice di accesso").
- **Template.** The **Card templates** screen lists **Access cards** (Italian: **Tessere di accesso**) after the other kinds. Reset asks: "Use the default access-card template again? The uploaded template is removed." (Italian: "Usare di nuovo il modello predefinito delle tessere di accesso? Il modello caricato viene rimosso."). The API kind is `access` at `/api/v1/card-templates/access`; the download is `access-cards.typ` and the preview `access-cards-preview.pdf`. Uploads are checked with four made-up cards: one with every field set, one with a very long title, name, and event name, one without a title, and one valid for a single day.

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
