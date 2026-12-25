# Manager tab: Substances and ingredients

**Legacy entry:** `HolonetManager` → “Sostanze & Ingredienti” (`HolonetWinControls\Sostanze\ControlSostanze`, `InsertSostanza`, `AggiungiComponente`, `ModiUso`; data access in `CommonBusiness\Sostanze\SostanzeManager`; cards in `Reports\CartelliniIngredienti` and `Reports\CartelliniSostanze`).

## Observed behavior

Filters by substance type, supports paged and text-filtered listing, shows components for a selected substance, and supports create, edit, clone, add/remove component, and printing ingredient or substance QR cards. A single selection may be repeated for multi-copy printing.

In detail, the legacy tab:

- Had four fixed substance types: 0 Ingredient, 1 Medicine, 2 Toxin, 3 Drug. The web pages tested these numbers in code: the chemistry workbench and substance identification accepted types 0 and 1, the biochemistry workbench and toxin identification accepted types 0, 2 and 3.
- Stored for each substance a name (up to 30 characters), a type, a required description, an effect, a required cost (a decimal number, 0 for priceless substances), an availability chosen from the same lookup list as items, an optional expiry date (only a future date was kept), a required use mode, a required efficacy value (a whole number), and an image field that was never filled.
- Offered the use modes INERTE, CONTATTO, INGESTIONE, INALAZIONE and INIEZIONE as a fixed list.
- Listed substances 50 at a time ordered by name, filtered by type, and searched the name and the effect.
- Used other substances of any type as components: an ordered list where the same component could appear twice, with no check for a substance containing itself. The workbenches matched a recipe only when the scanned ingredients came in the same order.
- Cloned a substance by copying its fields and components into a new substance.
- Created ten random QR codes per substance. Each printed card used one of them at random, and printing added missing codes. Printing one substance with “multiple” checked printed ten copies.
- Printed type 0 on a one-sided ingredient card (“INGREDIENTE”, the name, a QR code and the use mode, with the type, description and expiry beside it), and every other type on a two-sided substance card: on the front “CARTELLINO SOSTANZA”, a QR code and the use mode, without the name; on the back the name, type, description, effect, efficacy and expiry.

## Product model

Approved 2026-11-30. The player screens that read substances are [WEBFORM-20](../webforms/WEBFORM-20-identify-substance.md) and [WEBFORM-21](../webforms/WEBFORM-21-identify-toxin.md) (identification), and [WEBFORM-23](../webforms/WEBFORM-23-biochemistry-lab.md) and [WEBFORM-24](../webforms/WEBFORM-24-chemistry-lab.md) (workbenches). Event printing is [MANAGER-10](MANAGER-10-event-printing.md). Uploading ingredient-card and substance-card templates is [SPEC-33](../../SPEC-33-substance-card-templates.md).

A substance is a definition, like an item ([MANAGER-06](MANAGER-06-items-components.md)): it says what a kind of material is. The physical objects are its **copies**. Each printed card is one copy with its own QR code, and a copy can be deactivated when it is used up.

### Roles

Every substance has one of four fixed **roles**. The roles are game rules built into the product; their labels are localized.

| Role | Italian | Meaning | Recipe |
| --- | --- | --- | --- |
| Ingredient | Ingrediente | A building block used to make the other three roles. | None |
| Medicine | Medicinale | A beneficial substance, for example one that restores health or cures a condition. | Ingredients |
| Toxin | Tossina | A harmful substance, such as a poison or a bioweapon, for example one that paralyses for a fixed time or drains health over time. | Ingredients |
| Drug | Droga | A temporary boost that has a cost when it wears off, for example +2 to a score for 30 minutes, then −2 health. | Ingredients |

The later screens decide what they accept by role, never by type name:

| Screen | Uses (scans as input) | Makes and identifies |
| --- | --- | --- |
| Chemistry workbench ([WEBFORM-24](../webforms/WEBFORM-24-chemistry-lab.md)) and substance identification ([WEBFORM-20](../webforms/WEBFORM-20-identify-substance.md)) | Ingredient | Ingredient (identify only), Medicine |
| Biochemistry workbench ([WEBFORM-23](../webforms/WEBFORM-23-biochemistry-lab.md)) and toxin identification ([WEBFORM-21](../webforms/WEBFORM-21-identify-toxin.md)) | Ingredient | Ingredient (identify only), Toxin, Drug |

Effects, durations and costs are written as text in the effect field and the efficacy value. The product does not run timers or change character scores.

### Substance types

- A substance type has a generated identifier, a name, and a role. Each LARP names its own types, for example “Nerve agent” under Toxin or “Stim” under Drug.
- Names follow the item-type rules: required, 1–64 characters after trimming, without control characters, and unique among all substance types (case- and Unicode-normalization–insensitive). Substance types and item types are separate lists.
- The role is chosen when the type is created and never changes. To move substances to another role, administrators create a new type.
- Substance types can be renamed, archived and unarchived. Nothing is deleted. Lists show them by name, with their role.

### Substances

- A substance has a generated identifier, a name, a type, a rarity, an optional description, an optional effect, an optional image, a cost, an optional expiry date, a use mode, an efficacy value, and its recipe. Its role is the role of its type.
- Names are required, 1–64 characters after trimming, without control characters, and unique among all substances, archived ones included (case- and Unicode-normalization–insensitive). Substance names and item names are separate.
- The type and the rarity are required. When a substance is created, or its type or rarity changes, the new one must exist and not be archived. An edit may keep a type or rarity archived since.
- An edit can change the type only to one with the same role.
- The rarity comes from the rarity list of [MANAGER-06](MANAGER-06-items-components.md), shared by items and substances.
- The **description is public**: it tells what the substance **looks like**, not what it does. Every player sees it on the outside of the card when they pick it up. What the substance does goes in the effect, which is inside the card. (Stated by the user on 2026-12-25.) This holds for ingredients, medicines, toxins and drugs alike.
- The description and the effect are each up to 4,000 characters after trimming, without U+0000. Line breaks are kept. Blank means not set.
- The cost is a whole number from 0 to 999,999 (0 for priceless substances).
- The expiry is a date without a time. Any date is allowed, past ones included.
- The use mode is required and is one of a fixed list with localized labels: Inert (Inerte), Contact (Contatto), Ingestion (Ingestione), Inhalation (Inalazione), Injection (Iniezione).
- The efficacy is required and is a whole number from 0 to 999.
- Names, descriptions and effects are user content and are not translated.
- Substances can be archived and unarchived. Nothing is deleted. An archived substance cannot be printed, cannot be added to a recipe, and keeps its recipe and copies. At the workbenches it cannot be made, but its cards still work as inputs and a pending product can still be printed ([WEBFORM-23](../webforms/WEBFORM-23-biochemistry-lab.md), 2026-12-18).

### Image

- A substance may have one picture, with the item-image rules of [MANAGER-06](MANAGER-06-items-components.md): PNG, JPEG or WebP, up to 2 MB, found from the file's first bytes.
- The file is kept in the `SubstanceImages/` subfolder of the media folder (`Media:RootPath`), named by its identifier. Each upload gets a new identifier, so a file is never overwritten. Replaced and removed images are kept ([SPEC-31](../../SPEC-31-media-folder-layout.md)). Events record only the identifier, type and size.
- The backend serves the image with its stored type and `X-Content-Type-Options: nosniff`.
- The image is not printed on the card.

### Recipes

- An ingredient has no recipe. A medicine, toxin or drug has a recipe, which may be empty.
- A recipe lists ingredients only, each with a quantity from 1 to 99. Their order does not matter. A recipe has at most 20 different ingredients.
- An ingredient must exist to be added. Adding an archived ingredient is refused; an ingredient archived later is kept and marked.
- Adding an ingredient that is already in the recipe is refused; change its quantity instead.
- Two substances cannot have the same ingredients with the same quantities, so a workbench never has two answers. Empty recipes are exempt.
- Because ingredients have no recipe, a substance can never contain itself.
- Removing an ingredient from a recipe asks for confirmation.
- A medicine, toxin or drug has a **Recipe level**, a whole number from 0 to 99, default 0: the level a character needs at the workbench to make it. The substance dialog shows it only when the recipe is not empty. Emptying the recipe sets the level back to 0, so a hidden level never returns with a new recipe. A clone copies the level. A value outside 0 to 99 is refused with `errors.invalidRecipeLevel`. Added on 2026-12-18 and built with the first workbench row ([WEBFORM-23](../webforms/WEBFORM-23-biochemistry-lab.md)).

### Clone

- **Clone** opens the substance dialog filled with the chosen substance's fields, image and recipe, and a note that this is a clone. Saving creates a new substance; the name must be changed, because names are unique, and a non-empty recipe must be changed, because recipes are unique.
- Copies are never cloned.

### Copies and QR codes

- Copies follow the item rules of [MANAGER-06](MANAGER-06-items-components.md). A substance gets no QR code when it is created. Each printed card is a new **copy** with a new random QR code: 32 lower-case hexadecimal digits, the copy's public identifier, never an authentication credential.
- A copy records its substance, the print it belongs to, who printed it and when, and whether it is **active** or **deactivated**. New copies are active.
- Administrators can deactivate a copy and turn it back on, with a confirmation. The history keeps who did it and when. Later features deactivate copies as they are used, for example ingredients consumed by a workbench, so the same physical card cannot be used twice.
- A copy always shows its substance's current details, not what was printed on its card.
- Copies are never deleted.

### Printing

- The role decides the card: an ingredient prints on an **ingredient card**; a medicine, toxin or drug prints on a **substance card**.
- **Print cards** takes one or more substances and a number of copies from 1 to 50, used for every selected substance, up to 200 cards per print. All selected substances must use the same card; a selection that mixes ingredient cards and substance cards is refused with a clear error. It creates the copies and returns one PDF. Archived substances cannot be printed.
- The client gives every print an identifier before sending it. Sending the same identifier again with the same substances and number of copies returns the same cards and creates nothing new; with different content it is refused.
- **Reprint** prints existing copies again, chosen one by one or as a whole earlier print, with the same QR codes. It creates nothing new, and it works for archived substances and deactivated copies. A reprint follows the same one-card rule.
- **Preview cards** shows the selected substances with a sample QR code and saves nothing.
- The cards are rendered by Typst like item cards: four cards per A4 sheet, each row one card. The backend ships one default template for both cards; administrators can replace them as defined in [SPEC-33](../../SPEC-33-substance-card-templates.md).
- Changed by the user on 2026-12-24 and 2026-12-25, so that a stapled card does not tell what it does until a player identifies it or uses it:
  - Ingredient cards and substance cards have the same layout. They are printed on both sides of the paper, cut, folded in half like a book, and stapled.
  - **Front:** “Ingredient” or “Substance” by the kind of card, the copy's QR code, and the use mode. **Back:** the copy's code to type, and the public description when set. Medicines, toxins and drugs all say “Substance”, so the outside does not tell them apart.
  - **Inside:** the name, with the role under it, on one page; the type, the effect when set, the efficacy, and the expiry date when set on the other.
  - The code to type, the message after a print or a reprint, and the help under the description are those of items ([MANAGER-06](MANAGER-06-items-components.md)).
- Cost, rarity and image are not printed. Labels are localized; user content is printed as entered.

### Lists and rights

- The list shows substances 50 at a time, ordered by name, filtered by type (or all types), and searched by text in the name, description and effect (case-insensitive). Lists can show or hide archived substances. Changing the filter or the search starts again from the first page.
- Selecting a substance shows its fields, its role, its image, its recipe with quantities, and its copies grouped by print, each with its QR code, its state, who printed it and when.
- Readers and administrators can list and view everything and preview cards. Only administrators can create, edit, clone, archive, change recipes, print, reprint, and deactivate or turn on copies.
- Every change is an authorized, validated, auditable event-sourced command. Substance edits use optimistic concurrency: an edit made from an older version is refused with clear conflict feedback.

## Decisions

Approved with the user on 2026-11-30:

- Substances have their own backend types, parallel to items; only small helpers (name and text rules, image checks, Typst) are shared. [SPEC-34](../../SPEC-34-shared-copies-and-printing.md) later replaces the parallel copy and print code with one shared part.
- The API paths are `/api/v1/substance-types`, `/api/v1/substances`, `/api/v1/substance-copies`, `/api/v1/substance-images` and `/api/v1/substance-cards/{print,reprint,reprint-print,preview}`. The server picks the card from the role.
- Both kinds of card print with one embedded default template, `substance-cards.typ` (changed on 2026-12-24); `ingredient-cards.typ` is only the download name of the ingredient card's template. Uploading templates is [SPEC-33](../../SPEC-33-substance-card-templates.md).
- Recipes are unique across all substances, whatever their role.
- Mixed selections are refused by print, reprint and preview.
- The Management application has a **Substances** screen (Italian: **Sostanze**) after Items, laid out like the Items screen. A **Substance types** button opens the type list, whose rows read “Name (Role)”; a new type asks for a name and a role, and a rename changes only the name. Rarities stay managed on the Items screen.
- A new substance has no type, use mode or efficacy filled in; each must be chosen before saving.
- The recipe is shown only for medicine, toxin and drug types. In a new or cloned substance, choosing an ingredient type clears the recipe. An edit offers only types of the same role.
- In a new or cloned substance, the recipe is a draft sent with the first save. Removing a draft ingredient does not ask for confirmation, because nothing is saved yet. The draft checks the quantity (1 to 99) and the 20-ingredient limit in the ingredient dialog.
- A clone leaves a type or rarity archived since unselected, because a new substance cannot use it. Items clone the same way.
- The details show the role, the use mode and the efficacy.
- The card data and its labels are described in [Ingredient and substance cards](../../../architecture/substance-cards.md#the-cardsjson-data). The use mode is sent as localized text. The files are `ingredient-cards.pdf` and `substance-cards.pdf`.
- Error texts that name items get substance codes of their own; neutral codes are reused. Item and substance descriptions use `errors.invalidLongDescription` (4,000 characters).

## Acceptance criteria

- Administrators can filter by substance type, search by text, browse pages, and inspect the recipe of one substance.
- Substance types can be created with a role, renamed, archived and unarchived; a type's role cannot be changed.
- Create, edit and clone cover name, type, rarity, description, effect, image, cost, expiry, use mode, efficacy, and recipe as the role allows.
- Recipe additions, quantity changes and removals are validated, confirmed where destructive, and reflected immediately; ingredients-only, duplicate and duplicate-recipe refusals are explained.
- Card PDFs use the ingredient card or the substance card by role, include the correct metadata and QR code, and refuse mixed selections; multi-copy printing creates the requested number of copies without changing the substance.
- Copies can be listed, reprinted, deactivated and turned back on; a repeated print request creates no extra copies.
- Search, filter and paging do not silently discard unsaved edits or show results from a previous filter.
- Invalid type selections, empty results, and persistence failures have clear states and are never reported as successful saves.

## Verification

- xUnit tests cover the name, text, cost, expiry, use-mode and efficacy rules; unique names; type, role and rarity rules, including the fixed role and same-role type changes; the ingredients-only, quantity, limit, duplicate and duplicate-recipe rules; copy creation, card choice by role, mixed-selection refusal, repeated print requests, reprint, deactivation and reactivation; authorization; event emission; and concurrency conflicts.
- Integration tests render real PDFs of both cards with the bundled Typst and check their text and page count, and cover image upload, replacement and serving.
- API tests verify discovery, the actions offered to readers and administrators, and stable error codes.
- Management-client tests cover the filters, search, paging and selection, the substance dialog (create, edit, clone, image), the recipe and copy actions with their confirmations, the substance type list with roles, printing and preview, and English and Italian labels.
