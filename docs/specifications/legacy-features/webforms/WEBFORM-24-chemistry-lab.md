# Web feature: Chemistry workbench

**Legacy route:** `LaboratorioChimico\NewLaboratorioChimico.aspx`.

## Observed behavior

Requires legacy skill ID 1. Scans substance ingredient labels, lists chosen components, waits 45 seconds after submission, and resolves a configured recipe. The legacy UI accepts types 0 or 1 and resets after invalid combinations.

## Decisions

The workbench decisions of [WEBFORM-23](WEBFORM-23-biochemistry-lab.md) (approved 2026-12-18) apply. This workbench is the **Medical chemistry lab**: it takes ingredient cards and makes medicines, needs **Access Medical Chemistry Lab**, and uses **Improves Medical Chemistry** for the recipe level. It adds its products to the **Workbench products** screen built by WEBFORM-23. A failed mix follows the WEBFORM-23 failure rule, including the Failure uses up the inputs switch.

Chosen when this row was built (2026-12-26), for the user to check in the pull request:

- The Italian name is **Laboratorio di chimica medica**, as in Game settings. On home it comes just before the Biochemistry lab, the order of the flags and settings.
- Each lab has a bench of its own: cards on one bench are not on the other. A card can lie on both, and the attempt that finishes first uses it up.
- A mix that matches a toxin or drug recipe makes nothing here, and follows the failure switch of this lab.

## Acceptance criteria

- Access requires **Access Medical Chemistry Lab** or its **Open to everyone** switch ([SPEC-55](../../SPEC-55-game-settings.md)), checked on every server request.
- The acceptance criteria of [WEBFORM-23](WEBFORM-23-biochemistry-lab.md) on inputs, recipe level, attempts (one at a time across all workbenches, the limit of starts, a repeated **Make**, and cancelled, expired and abandoned attempts), atomic use-up, the failure switch and products apply. API tests that start attempts at the medical chemistry lab show that the limit and the one running attempt are shared with the other workbenches, and that a repeated **Make** returns the same attempt.
- Users can scan valid input cards, or type the code printed on them ([WEBFORM-23](WEBFORM-23-biochemistry-lab.md)), inspect/remove selected components, and reset the attempt.
- Only a server-defined valid recipe can produce a result; the client cannot declare a product or alter component identities.
- A valid result displays approved substance metadata (the description is public and tells what the medicine looks like, not what it does); an unknown/incompatible composition returns a clear recoverable result and retains or clears components according to a documented UX rule.
- Processing delay is configurable and server-controlled, and duplicate submissions do not create duplicate outcomes.
- Camera denial/unavailability is supported through CROSSCUT-01; this is fictional gameplay, not real chemistry advice.
