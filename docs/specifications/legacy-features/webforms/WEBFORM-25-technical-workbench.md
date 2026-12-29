# Web feature: Technical assembly workbench

> **Changed on 2026-12-26 (Phase G grooming):** the product of an item marked **Makes an empty datapad** prints as a new datapad with its own card, not as an item card ([SPEC-72](../../SPEC-72-workbench-datapads.md)).

**Legacy route:** `LaboratorioTecnico\NewCreazioneOggetti.aspx`.

## Observed behavior

Requires one of legacy skills 13, 66, or 132. Scans object/component QR labels, displays the selected components, waits 45 seconds, and resolves a configured item recipe. A match displays item details; incompatible components return an error and allow reset.

## Decisions

The workbench decisions of [WEBFORM-23](WEBFORM-23-biochemistry-lab.md) (approved 2026-12-18) apply. This workbench takes item cards and makes items with components, needs **Access Technical Workbench** (replacing the legacy skills 13, 66 and 132), and uses **Improves Item Creation** for the recipe level. It adds its products to the **Workbench products** screen built by WEBFORM-23; item products print on item cards, and those of an item marked **Makes an empty datapad** on datapad cards ([SPEC-72](../../SPEC-72-workbench-datapads.md)).

Chosen when this row was built (2026-12-26), for the user to check in the pull request:

- The Italian name is **Banco tecnico**, as in Game settings. On home it comes just after the Biochemistry lab, the order of the flags and settings.
- Every item card goes on the bench, also the card of an item that has components itself, because such an item can be a component of another one. An ingredient card, or any other card, is refused.
- An item that is made with its own recipe is not taken apart: its card counts as one card of that item.
- Items and substances do not print together, nor do the datapads of SPEC-72 with either. The Management app offers **Print** only for products of one kind, and the server refuses a print that mixes them and prints nothing.

## Acceptance criteria

- Only characters with **Access Technical Workbench**, or every character when its **Open to everyone** switch ([SPEC-55](../../SPEC-55-game-settings.md)) is on, can use the workbench; authorization is checked server-side.
- The acceptance criteria of [WEBFORM-23](WEBFORM-23-biochemistry-lab.md) on inputs, recipe level, attempts (one at a time across all workbenches, the limit of starts, a repeated **Make**, and cancelled, expired and abandoned attempts), atomic use-up, the failure switch and products apply. API tests that start attempts at the technical workbench show that the limit and the one running attempt are shared with the other workbenches, and that a repeated **Make** returns the same attempt.
- Users can scan valid component cards, or type the code printed on them ([WEBFORM-23](WEBFORM-23-biochemistry-lab.md)), review/remove them, reset the selection, and start an assembly attempt.
- Server-side recipe rules determine the assembled item; clients cannot change component identity, quantity, or outcome by editing hidden fields.
- A valid result shows the item's name, type, description, effect, charges, expiry and optional picture (cost and rarity stay hidden, as in identification; the description is public and tells what the item looks like, not what it does); invalid recipes produce a clear retryable outcome.
- Processing time is configurable, cancellation is supported, and repeated submit/network retry is idempotent.
- QR scanning uses CROSSCUT-01 and the feature is strictly an in-game simulation.
