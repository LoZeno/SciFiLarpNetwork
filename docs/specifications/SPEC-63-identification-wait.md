# SPEC-63: Identification wait

## Purpose and scope

Identifying an item or a substance used to answer at once. This specification adds a short wait between reading the card and showing the result, with the loading animation of the workbenches, so that identification feels like the medical analysis and the workbenches.

It covers the **Identify item** screen ([WEBFORM-19](legacy-features/webforms/WEBFORM-19-identify-item.md)) and the **Identify substance** screen, toxins included ([WEBFORM-20](legacy-features/webforms/WEBFORM-20-identify-substance.md), [WEBFORM-21](legacy-features/webforms/WEBFORM-21-identify-toxin.md)). Opening a datapad and the medical analysis do not change.

Requested by the user on 2026-12-26, during the backlog grooming before Phase G.

## Dependencies

- The game settings of [SPEC-55](SPEC-55-game-settings.md), and the identification screens above.
- The running analysis of [WEBFORM-06](legacy-features/webforms/WEBFORM-06-manual-medical-analysis.md), whose server rules this specification follows.

## Product model

Approved with the user on 2026-12-26.

### Settings

The **Wait times** section of the Game settings screen gets two more settings:

| Setting | Italian | Default | Range |
|---|---|---:|---|
| Item identification | Identificazione oggetti | 5 s | 0–600 s |
| Substance identification | Identificazione sostanze | 5 s | 0–600 s |

- Toxins and drugs use the substance setting. They share one screen, so a different wait would tell the player what the card is before the result.
- An identification keeps the wait in force when it started.

### What waits

| Card or code | Answer |
|---|---|
| Unknown or malformed code | At once, `errors.codeNotRecognized` |
| Card of another kind | At once, `errors.notAnItem` or `errors.notASubstance` |
| Substance the character cannot identify | After the wait, `errors.substanceNotIdentifiable` |
| Identified item or substance | After the wait |

### Rules

- The server starts the clock and sends nothing of the result before the wait ends. While the wait runs, a substance the character cannot identify looks exactly like one it can.
- The result is fixed when the identification starts, and a change made during the wait shows only in the next one.
- Every answer about a running identification carries the seconds left, worked out by the server. Asking too early returns them and changes nothing.
- A character has one running identification at a time. Starting another, on either screen, stops the old one. Asking for a stopped one answers `errors.identificationStopped`: “This identification was stopped. Start it again.” (Italian “Questa identificazione è stata interrotta. Avviala di nuovo.”).
- An identification belongs to the session that started it.
- A start carries a client request id, with the same exception as an analysis start in the [event-sourced domain](../architecture/event-sourced-domain.md) document: the client does not close an old id.
- With a wait of 0, the result shows at once.
- Any limit on wrong codes that these screens have today stays as it is.

### Screen

- While it runs, a panel in front shows the workbench loading animation, “Identification in progress” (Italian “Identificazione in corso”) and a **Stop** button (Italian: **Interrompi**).
- The result then opens in the same place as today. Leaving the page stops the identification.
- When the result cannot be reached, the panel offers **Retry**, which asks for the result again and starts nothing.

### Decided when it was built

- An identification that another session asks for, or that was replaced, answers `errors.identificationStopped`, as a stopped analysis does.
- A character who loses the skill during the wait gets `errors.characterSkillRequired`, because the screen itself is refused.
- A character can start at most 30 identifications a minute, items and substances together, because every start is saved for good. Over the limit, the server answers `errors.tooManyIdentifications`: “Too many identifications. Wait a minute and try again.” (Italian “Troppe identificazioni. Attendi un minuto e riprova.”). The limit is higher than the 10 of medical analysis, so that a player who scans many cards does not meet it. A refused code does not count.
- When the card replaces the running panel, the keyboard focus moves to the card's name, so that a late press of **Stop** does not close the result.
- With a wait of 0, a substance that the character cannot identify is refused on the scan panel, where the other refusals show.

## Acceptance criteria

- Both settings can be viewed, changed, restored and validated like the other wait times.
- No answer before the end of the wait holds the name, kind, picture identifier or any other fact of the card, nor whether the character can identify it, with an API test for an identifiable and a non-identifiable substance.
- An unknown code and a card of another kind answer without a wait and start nothing.
- Changing the setting, the item or the substance during a wait leaves the running identification unchanged, each with a test.
- A second start stops the first one, and a repeated start with the same request id returns the same identification, with API tests.
- The panel uses the shared loading animation, respects reduced motion, and is announced to screen readers.
- All labels and messages are in English and Italian.

## Verification

- xUnit and API tests cover the rules above, a wait of 0, another session of the same character, and the new settings.
- Management-client tests cover the two new fields.
- Web client tests cover the wait, **Stop**, leaving the page, **Retry**, and each kind of answer. Storybook gets a story for the running identification on each screen ([SPEC-52](SPEC-52-storybook.md)).
