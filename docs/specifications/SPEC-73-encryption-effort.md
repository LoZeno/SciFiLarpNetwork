# SPEC-73: Encryption effort

## Purpose and scope

Until now, encrypting a whole inbox, Storage, datapad or folder took as long as encrypting one file. So the best choice was always to encrypt everything whole, at the highest level. This specification makes the time grow with what is protected, so that players choose what is worth protecting, and closes the ways around it. It also makes the keystroke cap count fairly.

Requested by the user on 2026-12-30.

## Dependencies

- The settings and formulas of [SPEC-26](SPEC-26-hacking-game-settings.md), and the encryption minigame of [CROSSCUT-04](CROSSCUT-04-hacking-simulation-rules-update.md).
- The encryption request of [WEBFORM-08](legacy-features/webforms/WEBFORM-08-personal-files.md), [WEBFORM-22](legacy-features/webforms/WEBFORM-22-computer-console.md) and [WEBFORM-33](legacy-features/webforms/WEBFORM-33-messages.md).
- Datapad encryption ([SPEC-67](SPEC-67-datapad-encryption.md)), and the levels of inboxes and Storages ([SPEC-69](SPEC-69-inbox-and-storage-protection.md)).

Where this specification differs from those, this one holds.

## Product model

Items marked **(user)** were decided with the user on 2026-12-30. Items marked **(proposed)** follow from them, and are for the user to check.

### The time of an encryption

- **(user)** An item pays for the **levels it gains**: the new level minus its effective level now, the highest level on its path. An item already at the new level or above pays nothing.
- One file or message takes `encryptionSecondsPerLevel × levels gained`.
- **(user)** A folder, inbox, Storage or datapad takes the sum of the times of all the files or messages in it, at any depth, multiplied once by the **group factor**, 50 % by default. The whole tree is walked, down to the last subfolder: a folder with two subfolders of 3 files each counts 6 files. Folders themselves add nothing, so nesting them gives no second discount.
- **(user)** A folder never takes less than one file would. An empty folder can be encrypted, at that price.
- **(user)** A whole inbox, Storage or datapad counts as at least 10 items, each gaining the levels the whole gains.
- **(user)** The time of a folder or a whole is at most the **longest time**, 15 minutes by default. The limit can be turned off. It never shortens a single file or message.
- **(user)** An inbox counts its received and its sent messages. **(proposed)** Messages hidden by the owner count too, because hackers can reach them ([WEBFORM-12](legacy-features/webforms/WEBFORM-12-hacked-inbox.md)).
- **(proposed)** An encryption that gains nothing, or lowers the level, counts as gaining one level.
- **(proposed)** In a datapad, a folder that is locked for the character counts as one item at level 0, so the time does not tell what is inside it.

```
gain(item)   = max(0, newLevel − effectiveLevel(item))
nodeGain     = max(1, newLevel − effectiveLevel(node))
oneItem      = encryptionSecondsPerLevel × nodeGain

file/message = oneItem
folder       = max(oneItem, groupFactor × encryptionSecondsPerLevel × Σ gain(files inside))
whole        = groupFactor × encryptionSecondsPerLevel × max(Σ gain(items inside), minimumItems × nodeGain)

seconds      = folder or whole: min(round up, longest time); file or message: as it is
keys         = max(1, maxKeystrokesPerSecond × seconds)
```

Test vectors, with the default settings and everything at level 0 at first:

| What | Level | Time |
|---|---:|---:|
| One file | 3 | 1:30 |
| Empty folder | 3 | 1:30 |
| Folder with 1 file | 3 | 1:30 |
| Folder with 3 files | 3 | 2:15 |
| Folder with 2 subfolders of 3 files each (6 files) | 3 | 4:30 |
| Folder with 10 files, in 1 or in 5 nested folders | 4 | 10:00 |
| Folder with 100 files | 1 | 15:00 (25:00 with no limit) |
| Empty inbox, Storage or datapad | 4 | 10:00 |
| Storage with 10 files | 1 | 2:30 |
| The same Storage, then raised from 1 | 4 | 7:30 |

So a low gate in front of a high one costs nothing extra.

### Adding files to an encrypted folder

- **(user)** A file enters an encrypted folder only after the encryption game is played again, at the folder's level. This closes the trick of encrypting an empty folder and filling it later.
- **(proposed)** The level is the effective level of the folder. The game is needed only when the file, or a file inside a moved folder, gains a level by the move. A move between two folders at the same level needs none.
- **(proposed)** A moved file takes the time of one file. A moved folder takes the time of a folder with its contents, so many files can go in together at the group factor.
- **(proposed)** The move creates an encryption request for the item and its destination. The helper cannot choose the level, and reads “This goes into an encrypted folder, so its level is fixed.” (Italian “Va in una cartella cifrata, quindi il livello è fisso.”). A helper whose own level is lower is refused with `errors.encryptionLevelTooLow`: “This needs an encryption level of {level}.” (Italian “Serve un livello di cifratura {level}.”), and the request stays open for another helper.
- **(proposed)** The item stays where it was until the owner confirms. Giving up changes nothing.
- **(proposed)** A new file written inside an encrypted folder is saved in the top folder first, by the copy rule for names, and then its move is requested. So the text is never lost. The screen says “Saved in the top folder. Encrypt it to move it into {folder}.” (Italian “Salvato nella cartella principale. Cifralo per spostarlo in {folder}.”).
- Changing the text of a file in an encrypted folder, adding an empty folder to it, and taking things out need no game. Taking things out keeps its warning.
- **(proposed)** The rule is for folders in a Storage. The Storage as a whole, and an inbox, cover what arrives later: messages come by themselves, and notes and copies must stay easy to save. The minimum of 10 items is the price of that.
- Players add nothing to folders of a datapad: stolen copies go to the top of a datapad at level 0 ([SPEC-68](SPEC-68-network-breach.md)). Game masters add, move and restore without a game.

### The price is checked when it is used

- The time is worked out when the helper opens the request, or when a datapad game starts, with the contents and settings of that moment. It does not change during the game.
- **(proposed)** When the owner confirms, the server works out the time again, without the longest time. When it is now higher than what was played for, nothing is saved, and the owner reads “This now needs a longer encryption than when it started. Undo what changed, or ask again.” (Italian “Ora serve una cifratura più lunga di quando è iniziata. Annulla ciò che è cambiato, o chiedi di nuovo.”, `errors.encryptionContentGrew`). That happens when files were added, when the item left an encrypted folder and so lost a level, or when the folder it is to go into got a higher level. The approval stays. A datapad is checked the same way when its encryption is saved, and the player reads “This now needs a longer encryption than when you started. Close this and encrypt it again.” (Italian “Ora serve una cifratura più lunga di quando hai iniziato. Chiudi e cifralo di nuovo.”).
- When a datapad game starts with another time than the level choice showed, or the chosen level is no longer offered, the choice is shown again first, as it is now: “The levels or their times have changed. Check them, then start the encryption.” (Italian “I livelli o i loro tempi sono cambiati. Controllali, poi avvia la cifratura.”). When no level is left, no game starts, and the panel says so.
- New messages never refuse the encryption of an inbox.

### Playing a long game

- **(user)** Progress is kept in the browser. After the panel is closed or the page is reloaded, the same character on the same device goes on from the same key, while the request or the datapad opening still holds. Time away does not count as playing.
- A finished game is not lost when its result is refused as too early, because of files added meanwhile, or because of another change saved at the same moment: **Try again** (Italian: **Riprova**) sends it once more, also after the panel was closed.
- **(proposed)** Once a helper has opened a request for a file, folder, inbox or Storage, closing the owner's pop-over only hides it. The item shows **Encryption in progress** (Italian: **Cifratura in corso**), with **Continue** (Italian: **Continua**) and **Cancel** (Italian: **Annulla**). **Cancel** asks first: “This encryption stops and your helper's work is lost.” (Italian “Questa cifratura si interrompe e il lavoro di chi ti aiuta va perso.”). A request for a message keeps its WEBFORM-33 rules.
- An item has one request at a time. When a helper has opened one, and the owner then asks to move the item into an encrypted folder that the request is not for, the question first says “An encryption of this is already in progress. If you go on, it stops and your helper's work is lost.” (Italian “Una cifratura di questo elemento è già in corso. Se continui, si interrompe e il lavoro di chi ti aiuta va perso.”). The old request is cancelled only once the new one exists.
- When the folder of a move is removed meanwhile, the pop-over says “This, or the folder it was to go into, is no longer there.” (Italian “Questo elemento, o la cartella in cui doveva andare, non c'è più.”), and closing it gives the request up.
- **(user)** After an approval the owner has 30 minutes to confirm.
- When a request runs out while its pop-over is closed, its item says “This encryption ran out before it was confirmed. Nothing was saved.” (Italian “Questa cifratura è scaduta prima della conferma. Non è stato salvato nulla.”) until the notice is closed or the item is encrypted again. A request that was used or cancelled, also in another tab, says nothing.
- An opened request lasts for the game of its longest offered level at the slow pace of CROSSCUT-04, plus **(proposed)** 30 minutes for pauses. A request nobody opened still lasts 5 minutes.
- **(user)** The server refuses an approval that comes before the shortest time has passed since that helper opened the request, with `errors.encryptionTooEarly`: “The encryption is not finished yet.” (Italian “La cifratura non è ancora finita.”). For a datapad the start of the game is recorded on the server, and the saving is checked in the same way. The server still does not check the keys.
- The level choice shows the time of each level for this item, as worked out by the server.
- The time hints at how much the owner has. This is accepted.

### Keystroke cap

- **(user)** Typing faster than the cap counts exactly as typing at the cap. Until now, 3.1 keys a second at a cap of 3 counted only 2.3, because a dropped key left a gap.
- The allowance refills steadily at the cap and saves up at most one second of keys. This holds for encryptions, hacking challenges and the demonstration page. The server's own rule for challenges does not change.
- The cue **Input too fast** and its texts are removed. The code on the screen moves on with every key pressed; only counted keys move the progress of an encryption or reach a challenge.

## Game settings

In the **Hacking** section, in the SPEC-26 stream:

| Setting | Default | Validation |
|---|---|---|
| Cost of a group (`encryptionGroupPercent`, Italian: **Costo di un gruppo**) | 50 % | Whole number from 1 to 99. |
| Limit the encryption time (`limitsEncryptionTime`, Italian: **Limita il tempo di cifratura**) | On | On or off. |
| Longest encryption time (`longestEncryptionMinutes`, Italian: **Tempo massimo di cifratura**) | 15 min | Whole number from 1 to 240. Kept, but not used, while the limit is off. |
| Smallest count of a whole (`encryptionMinimumItems`, Italian: **Conteggio minimo di un insieme**) | 10 | Whole number from 1 to 200. |

- Each has a short explanation on the screen.
- The preview adds, for each level, the time for a folder with 10 and with 50 files.

## Decided when it was built

- A datapad game lasts for the character's session, not for one opening of the datapad. So it goes on after the datapad is closed and opened again, or the page is reloaded.
- Starting a datapad game again goes on with the same game. It is a new game, with a new time, only when the item itself changed, when some level the player can choose needs more time now, or when the contents need so much less that a new game takes less than the rest of the old one, at every level the player can choose. Changed settings alone never start a new game, and when they make the new game longer, the old one goes on. The rest goes by the keys already pressed on the device, so time away does not shorten it. So nobody loses a game that is nearly done because a file was removed.
- Once the helper has finished, the item says how long the owner still has, in whole minutes by the server's clock: “Your helper has finished. Confirm within 29 min.” (Italian “Il tuo aiutante ha finito. Conferma entro 29 min.”). In the last minute it says “Your helper has finished. Confirm now: less than a minute is left.” (Italian “Il tuo aiutante ha finito. Conferma subito: manca meno di un minuto.”).
- The browser keeps the progress of the last 20 games.
- A new file for an encrypted folder is saved at the top of the Storage first, and then asks to be moved in.
- The refusal of a helper with too low a level names the level in its message and in the field `neededLevels`.

## Acceptance criteria

- Every test vector above has a domain test, and so have a changed group factor, a changed minimum, a changed limit and no limit.
- The time depends on the levels gained: a file already at or above the new level adds nothing, at any depth.
- An inbox counts received, sent and hidden messages.
- A file, a folder with contents and a new file each enter an encrypted folder only through a game at the folder's level. A move sent straight to the API without an approved request is refused and changes nothing.
- A move in which nothing gains a level, a text change, an empty folder and a move out ask for no game.
- A helper below the folder's level is refused, and another helper can then approve the same request.
- Files added between the opening and the confirmation refuse the confirmation. After they are taken out, the same approval works. A message that arrives meanwhile refuses nothing. Each has an API test.
- An early approval and an early datapad saving are refused, and the same ones are accepted once the time has passed.
- A game goes on from the same key after the panel is closed and after a reload, and time away does not shorten it. Another character on the same device does not see it.
- An owner can confirm 29 minutes after the approval, and not after 31.
- With a cap of 3, steady typing at 3, 3.1, 3.5, 4.5, 5 and 8 keys a second for a minute each counts 3 keys a second, plus at most one second of saved keys. No message about speed shows.
- Changing a setting never changes a game that has started.
- Administrators can change the four settings; readers only see them.
- All labels and messages are in English and Italian.

## Verification

- Domain tests cover the formulas; integration and API tests cover the requests, moves, prices, times and refusals, also for changes at the same moment.
- Management-client tests cover the four settings, their limits, and the preview.
- Web client tests cover the times shown, moving and writing into an encrypted folder, going on with a game, and the cap. Storybook gets stories for the new states ([SPEC-52](SPEC-52-storybook.md)).
- The wiki pages, screenshots and animations of encryption, personal files and the Game settings are updated in English and Italian.
