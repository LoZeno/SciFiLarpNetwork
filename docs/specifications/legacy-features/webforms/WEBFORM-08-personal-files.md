# Web feature: Personal files

**Legacy route:** `CartellaPersonale\FilePersonali.aspx`.

This feature precedes WEBFORM-33 because messaging can copy messages into the authenticated character's personal files.

## Observed behavior

For the signed-in character, lists saved files, allows creating a title/body file, stores line breaks and an optional encryption level, and displays a selected file. The legacy decryption-success callback is unimplemented.

## Product additions

Approved with the user on 2026-12-02. Personal files work like datapad files ([MANAGER-08](../manager-tabs/MANAGER-08-datapads-files.md)) and reuse its shared tree part:

- A character's personal files can be organized in folders, with the MANAGER-08 rules for names, uniqueness within a folder, moving, removing only empty folders, and the 200-item limit (per character), and no limit on depth.
- They are shown as a tree that expands and collapses and sorts by name or by creation date, folders first, with the MANAGER-08 defaults.
- Folders and files have an encryption level that works as a gate from the parent down, by the rule of [SPEC-37](../../SPEC-37-datapad-hacking.md). The owner always sees their own files; gates apply to other characters, after a breach. The top of the tree inherits the level of the breached account ([WEBFORM-13](WEBFORM-13-hack-network-account.md)), and [WEBFORM-11](WEBFORM-11-hacked-files.md) applies the gates.
- Administrators read them in the Management application through [SPEC-39](../../SPEC-39-management-personal-files.md).

## Acceptance criteria

- A character can list, create, and read only their own personal files; file ownership is enforced server-side for every operation.
- A character can create, rename, move and remove folders, and move files between them, by the shared tree rules above.
- Creation validates title/content, preserves formatted text safely, and records optional fictional encryption metadata without claiming cryptographic protection unless real encryption is implemented.
- File display handles empty/long content and renders user-authored text safely, without interpreting it as HTML or script.
- If encryption/decryption gameplay is retained, unauthorized users see a clear locked state; the successful-decryption behavior is fully specified and tested rather than a stub.
- Save, retry, and error states do not lose the user's draft or create duplicate files after repeated submission.
- If personal files carry pictures or videos, they are stored in their own subfolder of the media folder and use the shared media library, as decided in [SPEC-30](../../SPEC-30-uploaded-file-storage-review.md).
