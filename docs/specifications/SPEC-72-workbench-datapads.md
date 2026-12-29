# SPEC-72: Making empty datapads at the workbench

## Purpose and scope

Hackers carry stolen files away on a read-write datapad ([SPEC-66](SPEC-66-datapads-as-drives.md)). Players should be able to make one in the game, at the technical workbench ([WEBFORM-25](legacy-features/webforms/WEBFORM-25-technical-workbench.md)). A workbench makes items, though, and an item card holds no files. This specification lets game masters mark an item as an empty datapad: when its product is printed, the server creates a new datapad and prints that datapad's card.

Requested by the user on 2026-12-26, during the backlog grooming before Phase G. The recipe itself is game content: game masters create it like any other item recipe.

## Dependencies

- Items and recipes ([MANAGER-06](legacy-features/manager-tabs/MANAGER-06-items-components.md)), and the technical workbench.
- The **Workbench products** screen, with its print, hand-over and cancel rules ([WEBFORM-23](legacy-features/webforms/WEBFORM-23-biochemistry-lab.md)).
- Datapads and their cards ([MANAGER-08](legacy-features/manager-tabs/MANAGER-08-datapads-files.md)), the shared print part ([SPEC-34](SPEC-34-shared-copies-and-printing.md)), and read-write datapads (SPEC-66).

## Product model

### The mark on an item

- An item with components has a checkbox **Makes an empty datapad** (Italian: **Crea un datapad vuoto**), off by default. The item dialog shows it beside the recipe level, only when the item has components. Emptying the recipe turns it off, and a clone copies it.
- Under it the dialog says: “When a player makes this item at the workbench, a new empty datapad is created and its card is printed.” (Italian “Quando un giocatore crea questo oggetto al banco, viene creato un nuovo datapad vuoto e ne viene stampato il cartellino.”).
- The item's details show the mark.
- It changes nothing else: the recipe, its level, the wait and the use-up of the cards follow the workbench rules.
- Printing the item from the **Items** screen still prints item cards, which hold no files.

### The product

- A success at the workbench adds a pending product with its pickup code, as for any item. The player sees the item's details.
- The product keeps the mark the item had when the attempt started, so a later change of the item does not change it.
- The **Workbench products** screen shows such a product as **Datapad**.

### Printing

- **Print cards** creates one new datapad for each selected product, and one card of it, in the same transaction that makes the product **Printed**. A refused print creates no datapad.
- The new datapad:
  - is empty, read-write, and at level 0;
  - is named after the item, with the first free number: “Empty datapad 1”, “Empty datapad 2”. A long name is shortened so that the number fits in the 64 characters;
  - takes the item's public description;
  - gets its own random access code.
- The cards use the datapad card and its template ([SPEC-36](SPEC-36-datapad-card-templates.md)).
- Datapad products print on their own, not with items or substances, by the WEBFORM-25 rule for products of one kind.
- Repeating a print with the same identifier returns the same cards and creates no datapad.
- The product links to its datapad. **Reprint** prints the same card again.

### Afterwards

- The datapad is a normal one: it is on the **Datapads** screen, and game masters can rename it, change it, or print more cards of it. More cards share the same files, for settings where linked devices do so.
- **Hand over** works as for every product.
- Cancelling a **Printed** datapad product deactivates its card, gives the datapad a new random access code, and archives it, in the same transaction. So neither code on the printed card opens it. Cancelling a **Waiting** one has no datapad to touch.
- A datapad card is not an item card: a workbench refuses it as an input, and **Identify item** answers as for any card of another kind.

### Chosen when this row was built

For the user to check in the pull request (2026-12-29):

- The products list has a new column **Kind** (Italian: **Tipo**) with **Item**, **Substance** or **Datapad**, because the list did not show the kind of a product before.
- The server ignores the mark on an item without components instead of refusing it, as it does with the recipe level.
- A number is free when no datapad has the whole name. So the number of a renamed datapad can be used again.
- After printing datapads the app does not ask to print on both sides, because datapad cards have one side.
- Cancelling also works when a game master already archived the datapad; it still gets a new access code.

## Acceptance criteria

- The mark can be set only on an item with components, is turned off with an emptied recipe, and is copied by a clone, each with a test.
- Printing three products of one marked item creates three datapads with different names, access codes and QR codes, one card each. A file copied to one is not on the others.
- A new datapad is empty, read-write and at level 0, and a player opens it by QR code and by access code.
- A name already used, by an archived datapad too, takes the next free number, and a 64-character item name still gives a valid name.
- Two prints of the same product at the same moment create one datapad. A repeated print identifier creates none. Each has an API test.
- A print that mixes datapad products with others is refused and creates nothing.
- Marking or unmarking the item after the attempt started does not change its product, with a test for each.
- After a printed product is cancelled, its QR code and its printed access code no longer open the datapad.
- Existing items have the mark off, and their products print as before.
- Every created datapad is in the event history, with the product and who printed it.
- All labels and messages are in English and Italian.

## Verification

- Domain and integration tests cover the mark, the names, the transaction, and the cancellation.
- API tests cover printing, repeats, mixed prints, and concurrent prints.
- Management-client tests cover the checkbox, the **Datapad** kind in the products list, printing and cancelling, in English and Italian.
