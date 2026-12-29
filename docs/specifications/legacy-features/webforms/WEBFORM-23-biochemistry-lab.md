# Web feature: Biochemistry workbench

> **Changed on 2026-12-26 (Phase G grooming):** the **Workbench products** screen gets a third kind of product, **Datapad**, made from an item marked **Makes an empty datapad** ([SPEC-72](../../SPEC-72-workbench-datapads.md)). It prints apart from items and substances, and printing creates the datapad. Cancelling a printed one also archives the datapad and gives it a new access code.

**Legacy route:** `LaboratorioBiochimico\NewLaboratorioBiochimico.aspx`.

## Observed behavior

Requires legacy skill ID 2. Scans substance labels as ingredients, appends them to a selected-ingredient list, waits 45 seconds after “create,” and resolves the ingredient set to configured substance data. A result is accepted only for types 0, 2, or 3; reset clears the list and result.

## Decisions

Approved with the user on 2026-12-18, during the backlog grooming before Phase F. The user approved the changes made during its review on 2026-12-18 and 2026-12-19. These decisions apply to all three workbenches: this row (the first), the chemistry workbench ([WEBFORM-24](WEBFORM-24-chemistry-lab.md)) and the technical workbench ([WEBFORM-25](WEBFORM-25-technical-workbench.md)) refer here.

### Workbenches

| Workbench | Access flag | Takes | Makes | Level from |
|---|---|---|---|---|
| Biochemistry lab (this row) | Access Biochemistry Lab | Ingredient cards | Toxins and drugs | Improves Biochemistry |
| Medical chemistry lab (WEBFORM-24) | Access Medical Chemistry Lab | Ingredient cards | Medicines | Improves Medical Chemistry |
| Technical workbench (WEBFORM-25) | Access Technical Workbench | Item cards | Items with components | Improves Item Creation |

- The access flag can be waived by the workbench's **Open to everyone** switch of [SPEC-55](../../SPEC-55-game-settings.md).
- A mix matches only products the workbench makes: a mix that matches a medicine recipe at the biochemistry lab makes nothing there.

### Inputs

- The player scans each card ([CROSSCUT-01](../../CROSSCUT-01-qr-capture.md)) or types the code printed on it, as in [WEBFORM-20](WEBFORM-20-identify-substance.md) (changed by the user on 2026-12-24, when cards got a code to type). A card counts once, whether it is scanned or typed.
  - Each card is one unit: three scans of the same ingredient give a quantity of 3, matched against the recipe quantities of [MANAGER-07](../manager-tabs/MANAGER-07-substances-ingredients.md) and [MANAGER-06](../manager-tabs/MANAGER-06-items-components.md).
- Refused cards, each with its own code:

  | Card | Code | English | Italian |
  |---|---|---|---|
  | Scanned twice | `errors.cardAlreadyOnBench` | This card is already on the bench. | Questo cartellino è già sul banco. |
  | Deactivated | `errors.cardUsedUp` | This card is used up. | Questo cartellino è esaurito. |
  | Wrong kind | `errors.wrongCardKind` | This card can't be used here. | Questo cartellino non può essere usato qui. |
  | Unknown code | `errors.codeNotRecognized` (WEBFORM-17) | This code is not recognized. | Questo codice non è riconosciuto. |

- The expiry date of an item or substance is information for the players and game masters only: a card past its date still works as an input, because MANAGER-06 and MANAGER-07 allow any date, past ones included.
  - A game master who wants a card to stop working deactivates it.
- The list shows each input with its count. The player can remove one, or **Reset** all.

### Recipe level

- Medicines, toxins, drugs and items with components get a **Recipe level** (Italian: **Livello ricetta**) (MANAGER-06, MANAGER-07), a whole number from 0 to 99, default 0.
- The character's level at a workbench is the number of its skills with the workbench's improvement flag, counted by the MANAGER-02 rule; the flag counts when the character has the access flag or the workbench is open to everyone (SPEC-55).
- A product is made only when the character's level is equal to or greater than the recipe level. A rules system that does not use levels leaves every recipe at 0, so every character with access can make every recipe.
- When the mix matches a recipe but the level is too low, the workbench answers “These parts make something beyond your skill.” without naming the product, and uses up nothing.

### Attempt

- **Make** starts an attempt. The wait time is the workbench's wait time of SPEC-55 (default 45 seconds); improvement flags do not shorten it.
  - The server starts the clock and gives the result only after the time has passed; a client timer cannot hurry it.
  - **Make** carries a client request id, recognised before the running attempt and the limit of starts are checked, by the client request id rules of the [event-sourced domain](../../../architecture/event-sourced-domain.md) document. A retry after a lost reply returns the same attempt with its first start time, cancels nothing and does not count as a start.
  - Every answer about a running attempt carries the seconds left, worked out by the server, because the clock of a venue device can be wrong ([WEBFORM-36](WEBFORM-36-news-feed.md)).
  - Asking for the result too early returns the running attempt with the seconds left and changes nothing.
- The mix is matched when **Make** starts the attempt.
  - The recipe, its quantities, its level and the character's level are the ones in force then; an edit during the wait changes nothing for that attempt.
  - Two things are still checked at the end: whether the product was archived, and whether the cards are still active.
- A character has one running attempt at a time, across all workbenches: starting a new one cancels the old one, which uses up nothing.
  - A character can start at most 10 attempts a minute, so a script cannot test every mix of the same cards. Over the limit, the server answers `errors.tooManyWorkbenchAttempts`: “Too many attempts. Wait a minute and try again.” (Italian “Troppi tentativi. Attendi un minuto e riprova.”).
- Cancelling or leaving the screen uses up nothing.
- An attempt completes only when the client asks for its result after the wait; the server completes nothing by itself.
  - An attempt whose result is not asked for within 5 minutes after the wait expires and uses up nothing, so a closed tab or a lost connection costs no cards.
  - Asking again for a completed attempt returns the recorded outcome and changes nothing more.
- Asking for the result of an attempt that was cancelled or has expired answers `errors.workbenchAttemptStopped`: “This attempt was stopped. Nothing was used up. Try again.” (Italian “Questo tentativo è stato interrotto. Non è stato consumato nulla. Riprova.”).
  - The bench keeps its list. It never answers “These parts don't make anything.”, which would make a right recipe look wrong.
  - This happens, for example, when the character starts another attempt on a second device.
- Archiving stops new cards only.
  - A recipe of an archived product matches nothing.
  - If the product is archived during the wait, the attempt makes nothing and uses up nothing, whatever the failure switch says: it answers “These parts don't make anything.”, never “They were used up.”, and keeps the list.
  - Cards of an archived ingredient or item still work as inputs.
- On success, every scanned card is used up (its copy is deactivated), so the same physical card cannot be used twice.
  - Completion deactivates all input copies atomically with optimistic concurrency; if another attempt used any of them up during the wait, this attempt fails with `errors.benchCardUsedUp`: “A card on the bench was used up elsewhere. Replace it and try again.” (Italian “Un cartellino sul banco è stato esaurito altrove. Sostituiscilo e riprova.”), makes no product, and uses up nothing else, whatever the failure switch says.
  - The answer names the used-up cards of the player's own list; the bench marks them and keeps the rest.
  - **Make** checks the cards too: a list with a used-up card is refused at once with the same answer, starts no attempt, cancels nothing and does not count as a start.
- On failure, the workbench answers “These parts don't make anything.” and keeps the list, to fix and retry. By default nothing is used up; the workbench's **Failure uses up the inputs** switch of SPEC-55 makes a failure use up every scanned card.
- When the switch is on (as it was when the attempt started), the failure answer is instead “These parts don't make anything. They were used up.”, and the list is cleared, because those cards no longer work.
  - While the switch is on, the bench says before **Make** that a failure uses up the cards; the player API sends only that effect, never the settings. A switch turned on while the bench is open is told before anything starts (see [Chosen when this row was built](#chosen-when-this-row-was-built)).
- Every attempt records the character, the workbench, the cards, the time and the outcome; a success also records the product.
- The outcomes of a finished attempt are normal results, not errors.
  - Their Italian texts are “Queste parti creano qualcosa al di là delle tue capacità.” (beyond the character's skill), “Queste parti non creano nulla.” (nothing made) and “Queste parti non creano nulla. Sono state consumate.” (nothing made, cards used up).
  - An attempt that fails because a card was used up meanwhile answers `errors.benchCardUsedUp`.

### Products

- The game cannot make a physical card by itself.
  - A success adds a **pending product** to the Management screen **Workbench products** (Italian: **Prodotti dei banchi di lavoro**), and the success screen shows the product's details and a **pickup code** of 6 characters from the alphabet `23456789ABCDEFGHJKMNPQRSTUVWXYZ` of [SPEC-44](../../SPEC-44-network-access-cards.md), matched without regard to case, unique among Waiting and Printed products.
- Each workbench screen has a **My products** list with the character's products, their pickup codes and their states.
  - The list covers all three workbenches, newest first, 20 per page, and shows only Waiting and Printed products by default, or all.
  - Reading it needs no access flag and no **Open to everyone** switch: home shows a **My products** tile (Italian: **I miei prodotti**) while the character has a Waiting or Printed product, so a player who loses access to a workbench can still show the code.
  - Scanning and **Make** keep the flag check.
- The Management screen lists products with time, character, workbench, product, pickup code and state, newest first, showing **Waiting** only by default, or all.
  - It shows 50 per page and updates live as the messages screen does ([MANAGER-04](../manager-tabs/MANAGER-04-messages.md)): a new product, a print, a hand-over or a cancellation reloads the page shown and keeps the page.
  - Products are selected on the page shown only, and changing page clears the selection.
  - A reload keeps the selected products that are still Waiting and still on that page, drops the others, and says how many were dropped.
  - The list is reloaded once after a reconnect.
  - States are **Waiting**, **Printed**, **Handed over** and **Cancelled** (Italian: **Annullato**).
  - A **pickup code** search finds the one Waiting or Printed product with that code, whatever the list shows, so a game master types the player's code and goes straight to the product.
- **Print cards** prints the selected waiting products through the normal print flow of [SPEC-34](../../SPEC-34-shared-copies-and-printing.md), one card each; items, substances and datapads ([SPEC-72](../../SPEC-72-workbench-datapads.md)) print separately, as their cards differ. The list shows which of the three a product is, under **Kind** (Italian: **Tipo**).
  - The products become **Printed** and link to their new copies.
  - Creating the copies and the change to Printed happen in one transaction with optimistic concurrency: if any selected product is already Printed or Handed over, the whole print is refused with `errors.productAlreadyPrinted`: “One of these products is already printed. Reload the list.” (Italian “Uno di questi prodotti è già stato stampato. Ricarica l'elenco.”), unless it repeats the same print identifier.
  - The print records the identifiers of its products, in the order of its copies, so each product has its own card even when two products are the same item. It can hold several products of one item beside products of others, with no event.
  - A repeat matches only when its products are the same too; otherwise it is refused as a print identifier already in use (SPEC-34).
  - A lost card is printed again with **Reprint**.
  - A pending product can still be printed here after its item or substance is archived, because the player already paid for it; this is the one exception to the rule that archived ones cannot be printed.
- **Hand over** asks for the pickup code the player shows; a wrong code is refused with `errors.wrongPickupCode`: “This pickup code does not match.” (Italian “Questo codice di ritiro non corrisponde.”).
  - The product becomes **Handed over**.
  - Only a **Printed** product can be handed over: for a **Waiting** one the search offers **Print cards** instead, and the server refuses the hand-over with `errors.productNotPrinted`: “Print the card before handing it over.” (Italian “Stampa il cartellino prima di consegnarlo.”).
  - A hand-over carries a client request id (event-sourced domain), recognised before the state and the code are checked, so a retry after a lost reply returns the first result.
  - Any other hand-over of the same product is refused with `errors.productAlreadyHandedOver`: “This product was already handed over.” (Italian “Questo prodotto è già stato consegnato.”).
- **Cancel product** (Italian: **Annulla prodotto**) closes one Waiting or Printed product that nobody collects (approved by the user on 2026-12-19). An administrator does it by hand, after a confirmation; nothing cancels a product by itself.
  - The product becomes **Cancelled**, which is final, and its pickup code is free again.
  - The used-up input cards stay used up.
  - The event records the administrator and the time.
  - A printed card is deactivated in the same transaction; one that is already deactivated stays so. Reactivating the card by hand later does not bring the product back.
  - The confirmation says: “Cancel this product? Its pickup code and its printed card will stop working. This cannot be undone.” (Italian “Annullare questo prodotto? Il codice di ritiro e il cartellino stampato non funzioneranno più. L'operazione non può essere annullata.”).
  - For a printed product that made a datapad ([SPEC-72](../../SPEC-72-workbench-datapads.md)), it says: “Cancel this product? Its pickup code and its printed card will stop working, and its datapad will be archived with a new access code. This cannot be undone.” (Italian “Annullare questo prodotto? Il codice di ritiro e il cartellino stampato non funzioneranno più, e il suo datapad verrà archiviato con un nuovo codice di accesso. L'operazione non può essere annullata.”).
  - Of a cancellation and a print or hand-over at the same moment, only one succeeds.
  - A product already handed over is refused with `errors.productAlreadyHandedOver`.
  - Printing, handing over or cancelling a cancelled product is refused with `errors.productCancelled`: “This product was cancelled.” (Italian “Questo prodotto è stato annullato.”).
  - A cancellation carries a client request id, as a hand-over does. It also carries the state the administrator saw: if a Waiting product was printed meanwhile, it is refused with `errors.productAlreadyPrinted`, so nobody cancels a new card without knowing.
- Readers see the screen; only administrators print, hand over and cancel. This row builds the screen; rows 84 and 85 add their products.

### Chosen when this row was built

Chosen on 2026-12-25, for the user to check in the pull request:

- An attempt belongs to the character, not to the session that started it. Signing in on another device does not stop it.
- **Make** checks the cards before the limit of starts, so a refused list never counts as a start.
- A used-up card is refused as used up even when it is already on the bench. Card identifiers the server does not know are refused with `errors.codeNotRecognized`.
- A repeated **Make** returns the attempt, never its result; the client always asks for the result separately.
- A cancelled attempt is recorded. One that expires leaves no event, because nothing happens at that moment.
- A handed-over product in a print is refused with `errors.productAlreadyPrinted`.
- **Reprint** works for several selected products at once.
- When the failure switch is turned on while a bench is open, **Make** is refused with `errors.failureNowUsesUpCards` until the player has seen the warning: “The risk changed. Nothing was used up. Read the warning, then press Make again.” (Italian “Il rischio è cambiato. Non è stato consumato nulla. Leggi l'avviso, poi premi di nuovo Crea.”). A switch turned off refuses nothing: the old warning stays until the screen is opened again.
- A page past the end of the Workbench products or My products list answers with the last page there is, as in the mailbox.
- In the Management list, a reload that comes from a live update waits while the administrator's own action or dialog is open. **Show all** ends a pickup code search. A page past the end gives way to the last one. **Reload** loads the list by hand.
- When the answer with the result was lost and the player presses **Stop**, the client cancels the attempt and then asks for the result once more. If the attempt was complete already, the player still sees what was made.
- A hand-over, cancellation or print is reported even when the list cannot be loaded again afterwards. A request that times out counts as a lost answer.
- A print whose answer is lost says that the cards may already be made, and points to **Show all products** and **Reprint**: the products may be printed by then, which takes them out of the selection.
- The web client's scan button is **Scan card** (Italian: **Scansiona cartellino**), beside **Type card code**.
- Used-up cards get a row of their own on the bench, marked **Used up**, until the player removes them.
- The bench keeps its cards while the player looks at another page, until sign-out or a reload of the page. A running attempt is still cancelled when the player leaves the screen.
- A result that arrives just after the player pressed **Stop** is shown, because its cards are used up.
- The server links **My products** on home only while there is something to collect. The workbench screen always links it, so the products already collected stay in reach there.

## Acceptance criteria

- Only authorized characters can use the workbench, enforced server-side.
- Users can scan valid input cards (or read them with the CROSSCUT-01 still-image fallback, or by typing the code printed on them), see each input with its count, remove/reset entries, and submit an explicit attempt; repeated, used-up and wrong-kind cards are refused. Each refusal has its own code (Inputs), with API tests.
- A card past its expiry date is accepted, with an API test.
- The server resolves the submitted card copies against configured recipes, quantities and recipe levels; client-supplied names or hidden IDs cannot fabricate a recipe.
- A success shows the product's name, type, role, description, effect, use mode, efficacy, expiry and picture (cost and rarity stay hidden, as in identification), uses up every input card, and adds a pending product with a pickup code; a mix beyond the character's level and a mix that makes nothing give their own clear outcomes. The description is public and tells what the product looks like, not what it does ([MANAGER-07](../manager-tabs/MANAGER-07-substances-ingredients.md)).
- Completion deactivates every input copy atomically with optimistic concurrency: if another attempt used up any of them meanwhile, the attempt fails with `errors.benchCardUsedUp` and makes no product.
- Two simultaneous attempts on the same cards make exactly one product.
- The answer names the used-up cards, and **Make** with such a card is refused at once, each with an API test; the bench marks those cards and keeps the others, with a web client test.
- A failure uses up nothing unless the workbench's **Failure uses up the inputs** switch is on; with the switch on, the bench warns before Make, and a failure says the parts were used up and clears the list, with a web client test; a mix beyond the character's level and a used-up card conflict use up nothing even with the switch on, tested with the switch on.
- Changing the wait time or the failure switch during a running attempt leaves that attempt unchanged, with a test.
- A new attempt cancels the character's running one, at any workbench, and an eleventh start within a minute is refused with `errors.tooManyWorkbenchAttempts`, both with API tests, including a wait time of 0.
- Repeating **Make** with the same request id returns the same attempt and start time, cancels nothing and uses up no start, with an API test.
- Asking for a result too early returns the seconds left and changes nothing, with an API test; after a repeated **Make**, a device clock ahead of or behind the server still asks for the result on time, with web client tests.
- Two simultaneous prints of the same Waiting product create exactly one copy, and the second is refused with `errors.productAlreadyPrinted`; a repeat of the same print identifier is not. Both are tested.
- The same print identifier with a different product of the same item is refused, and a print of two products of one item and one of another gives each product its own card, each with an API test.
- Handing over a Waiting product is refused with `errors.productNotPrinted`, with an API test.
- Repeating a successful hand-over with the same request id returns the first result; of two simultaneous hand-overs of one product one succeeds, and the other is refused with `errors.productAlreadyHandedOver`. Each has an API test.
- Cancelling a Waiting product and a Printed one makes each **Cancelled** and frees its pickup code, and the Printed one's card stops working at once, each with an API test. A reader cannot cancel, a handed-over product cannot be cancelled, and a cancelled one can be neither printed, handed over nor cancelled again. Repeating a cancellation with the same request id returns the first result. Of a simultaneous cancellation and hand-over exactly one succeeds, and cancelling as Waiting a product printed meanwhile is refused. Each has an API test.
- **My products** shows the state under all products and not by default, with a web client test, and Management-client tests cover the confirmation and the state in English and Italian.
- An abandoned attempt expires and uses up nothing, and a repeated request for a completed attempt returns the same outcome, each with an API test.
- Asking for the result of a cancelled attempt, and of an expired one, answers `errors.workbenchAttemptStopped`, each with an API test, and the bench keeps its list, with a web client test.
- An archived product cannot be made; one archived during the wait uses up nothing, keeps the list and never says the parts were used up, tested with the failure switch on; a pending product archived later can still be printed; cards of archived inputs work. Each case is tested.
- Editing a recipe's quantities or level during the wait changes nothing for a running attempt, tested with the failure switch on.
- Administrators set the **Recipe level** in the item and substance dialogs, shown only with a recipe, and readers only see it.
  - A value outside 0 to 99 is refused with `errors.invalidRecipeLevel`: “Use a whole number from 0 to 99 for the recipe level.” (Italian “Usa un numero intero da 0 a 99 per il livello ricetta.”), a clone copies the level, and emptying the recipe resets it to 0.
  - API and Management-client tests cover both dialogs, in English and Italian.
- Every attempt is recorded with the character, the workbench, the cards, the time and the outcome; a success also records the product.
- Simulated processing duration is configurable and server-controlled, and cancellation/reset prevents stale attempts from overwriting a newer one.
- The **Workbench products** screen lists, prints and hands over products, checking the pickup code (SPEC-44 alphabet, any case, unique among Waiting and Printed products); the pickup code search finds a Printed product while the list shows only Waiting ones, with a test; the **My products** list shows the character's products.
- API tests cover the paging of both lists.
- A character whose workbench access ends after a success can still read its products and pickup codes, with an API test, and sees the **My products** tile, with a web client test.
- A product made while the Management list is open appears without reloading by hand, with a Management-client test.
- When another administrator prints a selected product, or a new product moves a selected one to the next page, it leaves the selection with a note and the rest still prints, each with a Management-client test.
- QR capture follows CROSSCUT-01, with its still-image fallback and the typed code of WEBFORM-20; all content remains fictional game data.
