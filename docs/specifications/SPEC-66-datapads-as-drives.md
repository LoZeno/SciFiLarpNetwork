# SPEC-66: Datapads as drives

## Purpose and scope

Hackers carry stolen files away on a datapad ([SPEC-68](SPEC-68-network-breach.md)). For that, players must be able to change some datapads, and game masters must be able to protect the others. This specification adds a **read-only** or **read-write** setting to each datapad, lets players delete files from a read-write one, lets game masters bring deleted files back, and gives the full datapad its own message.

Requested by the user on 2026-12-26, during the backlog grooming before Phase G.

This row builds the setting, deleting and restoring. Copying stolen files in comes with [WEBFORM-11](legacy-features/webforms/WEBFORM-11-hacked-files.md) and [WEBFORM-12](legacy-features/webforms/WEBFORM-12-hacked-inbox.md), and encrypting with [SPEC-67](SPEC-67-datapad-encryption.md). Copying from a player's own Storage to a datapad is not part of Phase G.

## Dependencies

- [MANAGER-08](legacy-features/manager-tabs/MANAGER-08-datapads-files.md), its shared tree rules, and the **Datapads** screen of [WEBFORM-17](legacy-features/webforms/WEBFORM-17-manual-datapad-reader.md).
- The gates and openings of [SPEC-37](SPEC-37-datapad-hacking.md), and the Hacking log of [SPEC-65](SPEC-65-hacking-log.md).

## Product model

Approved with the user on 2026-12-26.

### Read-only and read-write

- A datapad is **read-only** (Italian: **sola lettura**) or **read-write** (Italian: **lettura e scrittura**). Every datapad starts read-only.
- Administrators choose it in the datapad's dialog, with the note “Players can copy files to a read-write datapad, delete its files and encrypt it.” (Italian “I giocatori possono copiare file su un datapad in lettura e scrittura, eliminarne i file e cifrarlo.”).
- Read-only stops players from copying in, deleting and encrypting. Reading, hacking and **Save to Storage** still work.
- Every player screen that shows the datapad marks a read-only one with **Read-only** (Italian **Sola lettura**).
- A change to a read-only datapad is refused with `errors.datapadReadOnly`: “This datapad is read-only.” (Italian “Questo datapad è in sola lettura.”).
- The setting never limits game masters. It is not printed on the card.
- All cards of a datapad show the same files, so a file copied to one shows on all of them. That is wanted: it lets a setting have linked devices that share files at once. The dialog's note goes on: “All its cards share the same files. Print only one card if you don't want that.” (Italian “Tutti i suoi cartellini condividono gli stessi file. Stampane uno solo se non lo vuoi.”).
- [SPEC-72](SPEC-72-workbench-datapads.md) lets players make empty read-write datapads at the technical workbench.

### Deleting files

- On the **Datapads** screen, an open file or folder of a read-write datapad has **Delete** (Italian: **Elimina**). Any character who has it open can use it.
- It asks first: “Delete {name}? You can't bring it back.” (Italian “Eliminare {name}? Non potrai recuperarlo.”).
- A locked item cannot be deleted before it is hacked. A folder can be deleted only when it is empty, by the MANAGER-08 rule.
- For players the item is gone for good. A copy saved to a Storage is not touched.
- An item changed or deleted since it was read is refused with `errors.changedOnAnotherDevice` ([WEBFORM-08](legacy-features/webforms/WEBFORM-08-personal-files.md)).
- A delete carries a client request id, by the rules of the [event-sourced domain](../architecture/event-sourced-domain.md) document.

### Bringing files back

- In the Management application, **Show deleted** (Italian: **Mostra eliminati**) adds the deleted folders and files of the selected datapad to its tree, marked, with who deleted each one and when. This covers items deleted by players and by game masters.
- Administrators can **Restore** (Italian: **Ripristina**) one, with its text and its level as they were.
  - It returns to its folder, or to the top when that folder is gone.
  - When its effective level would be lower than when it was deleted, for example because only its lost folder protected it, the question shows the old and the new level, and nothing is restored until the administrator confirms. A confirmed restore keeps the item's own level; the administrator can raise it afterwards.
  - A name used meanwhile gives it the first free numbered suffix, by the WEBFORM-08 copy rule.
  - The text comes back from the event history, because a deleted file keeps none in the current data.
  - A picture or video removed from the library meanwhile shows as unavailable. The next edit of that file must take it out. **Save to Storage** still works on it: the copy leaves the missing picture or video out and keeps its describing text.
  - Characters who had opened it by hacking must hack it again.
  - The character who encrypted it ([SPEC-67](SPEC-67-datapad-encryption.md)) keeps their access when it returns to its own folder, and loses it when it goes to the top because that folder is gone, as after a move.
- Readers can see deleted items and cannot restore them.

### A full datapad

- The limit stays 200 folders and files that are not deleted, so deleting makes room.
- A player's copy to a full datapad is refused with `errors.datapadFull`: “This storage drive is full.” (Italian “Questa unità di memoria è piena.”). This row adds the code and its texts; the rows that copy use it.
- A restore into a full datapad is refused with the message the Management application already shows for the limit.

## Decided when it was built

- The datapad's dialog has the two choices **Read-only** and **Read-write** under **What players can do**, and the datapad's details show the choice. Changing a datapad through the API must name the setting; a new datapad that does not name it is read-only.
- A datapad's own version covers the setting, so two administrators cannot overwrite each other's choice unseen.
- **Delete** is on every open folder in the tree, also on one that is not empty: the server refuses that one with the MANAGER-08 message. For a file it is in the opened file. An archived datapad still allows deletes, because its cards still open it.
- A delete names the opening, by the WEBFORM-17 rules, so a stopped card or a changed access code stops deletes too. It is decided on the datapad as it is stored when the delete is saved, so of two deletes of one file only one happens.
- The player learns that the datapad has become read-only, or that the item has changed, from the refusal, and **Reload** shows the datapad as it is now.
- The Computer's **Hack a datapad** section shows the **Read-only** mark too, and never offers **Delete**.
- The effective level is the highest level on the way to the item: the datapad's hacking difficulty, the folders above, and its own. The server keeps the one an item had when it was deleted.
- A restore that lowers the level needs the level the administrator saw. When it has changed since, the server refuses with `errors.datapadRestoreLowersLevel` and the question is asked again with the new levels. Restoring an item that is already back is refused with `errors.concurrentChange`.
- The Hacking log gets the kinds **Deleted** and **Restored**, for datapad folders and files. A restore names the administrator and has no network or device.
- Items deleted before this row can be restored too: on start, `DatapadRemovalBackfill` rebuilds their datapads from the events. When the events do not say who deleted an item, it shows only when it was deleted. Those old events do not name the item, so the Hacking log has no entry for them.

## Acceptance criteria

- Every existing and new datapad is read-only until an administrator changes it.
- Players cannot delete anything on a read-only datapad, checked on the server, and see the **Read-only** mark.
- Turning a datapad read-only stops deletes at once for a player who already has it open.
- On a read-write datapad, a character deletes an open file after a confirmation; it leaves every player's view, and the 200 count goes down by one.
- A locked item and a folder that is not empty cannot be deleted. The refusal does not reveal what is inside.
- A restored file has its text, title, level and media as before, with tests for a missing folder, a used name, a full datapad, and a removed picture. Saving that last one to a Storage makes a copy without the picture and with its text, with an API test.
- Restoring a level 0 file whose level 5 folder is gone shows both levels and restores nothing until it is confirmed. A restore that lowers nothing asks nothing about levels.
- Deletes and restores are in the event history and in the Hacking log, with who and when.
- Repeating a delete with the same request id changes nothing more.
- All labels and messages are in English and Italian.

## Verification

- xUnit and integration tests cover the setting, deleting, restoring and the limit, with concurrent deletes of one file.
- API tests verify who may delete and restore, and each error code.
- Management-client tests cover the dialog, **Show deleted** and **Restore** for administrators and readers.
- Web client tests cover the mark, **Delete**, its question and its refusals. Storybook gets stories for a read-write and a read-only datapad ([SPEC-52](SPEC-52-storybook.md)).
