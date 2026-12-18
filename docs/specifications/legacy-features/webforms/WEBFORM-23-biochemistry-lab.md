# Web feature: Biochemistry workbench

**Legacy route:** `LaboratorioBiochimico\NewLaboratorioBiochimico.aspx`.

## Observed behavior

Requires legacy skill ID 2. Scans substance labels as ingredients, appends them to a selected-ingredient list, waits 45 seconds after “create,” and resolves the ingredient set to configured substance data. A result is accepted only for types 0, 2, or 3; reset clears the list and result.

## Decisions

Approved with the user on 2026-12-18, during the backlog grooming before Phase F. They apply to all three workbenches: this row (the first), the chemistry workbench ([WEBFORM-24](WEBFORM-24-chemistry-lab.md)) and the technical workbench ([WEBFORM-25](WEBFORM-25-technical-workbench.md)) refer here.

### Workbenches

| Workbench | Access flag | Takes | Makes | Level from |
|---|---|---|---|---|
| Biochemistry lab (this row) | Access Biochemistry Lab | Ingredient cards | Toxins and drugs | Improves Biochemistry |
| Medical chemistry lab (WEBFORM-24) | Access Medical Chemistry Lab | Ingredient cards | Medicines | Improves Medical Chemistry |
| Technical workbench (WEBFORM-25) | Access Technical Workbench | Item cards | Items with components | Improves Item Creation |

- The access flag can be waived by the workbench's **Open to everyone** switch of [SPEC-55](../../SPEC-55-game-settings.md).
- A mix matches only products the workbench makes: a mix that matches a medicine recipe at the biochemistry lab makes nothing there.

### Inputs

- The player scans each card ([CROSSCUT-01](../../CROSSCUT-01-qr-capture.md)) or types its 32-character code. Each card is one unit: three scans of the same ingredient give a quantity of 3, matched against the recipe quantities of [MANAGER-07](../manager-tabs/MANAGER-07-substances-ingredients.md) and [MANAGER-06](../manager-tabs/MANAGER-06-items-components.md).
- Scanning the same card twice is refused: “This card is already on the bench.” A deactivated card is refused: “This card is used up.” A card of the wrong kind is refused.
- The list shows each input with its count. The player can remove one, or **Reset** all.

### Recipe level

- Medicines, toxins, drugs and items with components get a **Recipe level** (MANAGER-06, MANAGER-07), a whole number from 0 to 99, default 0.
- The character's level at a workbench is the number of its skills with the workbench's improvement flag, counted by the MANAGER-02 rule; the flag counts when the character has the access flag or the workbench is open to everyone (SPEC-55).
- A product is made only when the character's level is equal to or greater than the recipe level. A rules system that does not use levels leaves every recipe at 0, so every character with access can make every recipe.
- When the mix matches a recipe but the level is too low, the workbench answers “These parts make something beyond your skill.” without naming the product, and uses up nothing.

### Attempt

- **Make** starts an attempt. The wait time is the workbench's wait time of SPEC-55 (default 45 seconds); improvement flags do not shorten it. The server starts the clock and gives the result only after the time has passed; a client timer cannot hurry it.
- Cancelling or leaving the screen uses up nothing.
- On success, every scanned card is used up (its copy is deactivated), so the same physical card cannot be used twice.
- On failure, the workbench answers “These parts don't make anything.” and keeps the list, to fix and retry. By default nothing is used up; the workbench's **Failure uses up the inputs** switch of SPEC-55 makes a failure use up every scanned card.
- Every attempt records the character, the workbench, the cards, the time and the outcome; a success also records the product.

### Products

- The game cannot make a physical card by itself. A success adds a **pending product** to the Management screen **Workbench products** (Italian: **Prodotti dei banchi di lavoro**), and the success screen shows the product's details and a **pickup code** of 6 letters and digits.
- Each workbench screen has a **My products** list with the character's products, their pickup codes and their states.
- The Management screen lists products with time, character, workbench, product, pickup code and state, newest first, showing **Waiting** only by default, or all. States are **Waiting**, **Printed** and **Handed over**.
- **Print cards** prints the selected waiting products through the normal print flow of [SPEC-34](../../SPEC-34-shared-copies-and-printing.md), one card each; items and substances print separately, as their cards differ. The products become **Printed** and link to their new copies.
- **Hand over** asks for the pickup code the player shows; a wrong code is refused. The product becomes **Handed over**.
- Readers see the screen; only administrators print and hand over. This row builds the screen; rows 80 and 81 add their products.

## Acceptance criteria

- Only authorized characters can use the workbench, enforced server-side.
- Users can scan multiple valid ingredient labels, see the ordered ingredient set, remove/reset entries, and submit an explicit analysis attempt.
- The server resolves the submitted ingredient identities against configured recipes; client-supplied names or hidden IDs cannot fabricate a recipe.
- A valid configured result displays its approved name, category, effects, usage, efficacy, expiry, cost, and optional image; invalid combinations give a clear no-result outcome.
- Simulated processing duration is configurable and cancellation/reset prevents stale attempts from overwriting a newer one.
- QR capture and non-camera fallback follow CROSSCUT-01; all content remains fictional game data.
