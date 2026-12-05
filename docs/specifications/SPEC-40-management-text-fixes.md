# SPEC-40: Management application text fixes


## Purpose and scope

Fix two texts in the Management application that read wrong. Both were found while writing the user wiki on 2026-12-05.

Requested by the user on 2026-12-05. Only texts change; no behaviour changes.


## Dependencies

- The print confirmations of [MANAGER-06](legacy-features/manager-tabs/MANAGER-06-items-components.md), [MANAGER-07](legacy-features/manager-tabs/MANAGER-07-substances-ingredients.md) and [MANAGER-08](legacy-features/manager-tabs/MANAGER-08-datapads-files.md).
- The Conditions screen of [MANAGER-09](legacy-features/manager-tabs/MANAGER-09-infections.md) and the Characters screen of [MANAGER-01](legacy-features/manager-tabs/MANAGER-01-players-characters.md).


## Problems

### Print confirmation for one card

`items.confirmPrint`, `substances.confirmPrint` and `datapads.confirmPrint` always use the plural:

- English: "Print 1 new cards? Each card is a new copy with its own QR code."
- Italian: "Stampare 1 nuovi cartellini? Ogni cartellino è una nuova copia con il proprio codice QR."

When one card is printed, the text must use the singular, for example "Print 1 new card? The card is a new copy with its own QR code." and "Stampare 1 nuovo cartellino? Il cartellino è una nuova copia con il proprio codice QR.".

### Clear-search button on the Conditions screen

The Conditions screen reuses `players.clearSearch`, "Back to the player's characters" ("Torna ai personaggi del giocatore"). The Conditions screen has no selected player: before a search it lists every character. The label must describe what the button does there, for example "Show all characters" ("Mostra tutti i personaggi"), with its own key. The Characters screen keeps its current label.


## Acceptance criteria

- Printing one item, substance or datapad card asks with the singular text in English and Italian; printing more asks with the plural text.
- The Conditions screen's clear-search button has a label of its own that fits that screen, in English and Italian. The Characters screen label is unchanged.
- The exact texts are approved by the user before implementation.


## Verification

- Unit tests check the singular and plural print confirmations for each catalog, in both languages.
- A test checks that the Conditions screen's clear-search label uses its own key.
- The user checks both screens by hand in the running application.
