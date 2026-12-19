# SPEC-38: Message bodies in content Markdown

> **Changed by [WEBFORM-33 Mailbox and messaging](legacy-features/webforms/WEBFORM-33-messages.md) on 2026-12-18 (built with row 68):** `MediaIds` also holds the media of every attachment, so the in-use check and its handling of a removal at the same moment cover attachments too.


## Purpose and scope

Message bodies in [MANAGER-04](legacy-features/manager-tabs/MANAGER-04-messages.md) are plain text. News stories ([MANAGER-05](legacy-features/manager-tabs/MANAGER-05-news.md)) and datapad files ([MANAGER-08](legacy-features/manager-tabs/MANAGER-08-datapads-files.md)) use the shared content Markdown of [SPEC-35](SPEC-35-shared-media-library.md), with pictures and videos from the shared media library, and are edited with the news editor. This specification moves message bodies to the same format and editor.

Requested by the user on 2026-12-01. The user also confirmed that media placed in a message can never be removed from the library, because messages never change.


## Product model

- A message body is content Markdown, with the MANAGER-05 body rules: CommonMark stored exactly as typed, required, up to 10,000 characters, not only whitespace, without U+0000; raw HTML and links shown as text; pictures and videos placed with `![text](media:<media id>)`, at most 10, each naming a media item that is not removed.
- Media uploaded from the message dialog records the origin **Messages** (Italian: **Messaggi**) and is kept in the `Messages/` subfolder of the media folder.
- A sent message never changes and is never deleted (MANAGER-04). So a media item placed in any message stays in use for good, and can never be removed from the library.
- Every other MANAGER-04 rule is unchanged: senders, recipients, titles, replies, repeated submission, lists, live updates, rights, and the record of every opening.


## Build decisions

Approved by the user on 2026-12-03.

1. A body that breaks the length, whitespace or U+0000 rules keeps `errors.invalidMessageBody`.
2. Media problems use the news codes: `errors.externalImage`, `errors.missingMediaText`, `errors.invalidMediaReference`, `errors.tooManyMedia`, `errors.unknownMedia` and `errors.optionsOnPicture`.
3. A message places at most 10 pictures and videos. The message collection advertises `maximumMediaPerMessage`.
4. The origin is `MediaOrigin.Messages` (value 3, API name `messages`), kept in `Messages/`.
5. `MessageSent` and `MessageDocument` record `MediaIds`: the distinct media the body places, in document order. Local and test databases are reset.
6. A send that loses a race with a media removal, with a copy of itself, or with another message placing the same media, runs again. It then answers `errors.unknownMedia`, the message already sent, or its own message. Messages add no `errors.concurrentChange`. A send tries at most 5 times; after that it fails with a server error. Changed on 2026-12-19: five tries were meant for a few administrators. Row 66 changes the shared in-use check so that saves placing the same media never conflict with each other, only with its removal ([WEBFORM-08](legacy-features/webforms/WEBFORM-08-personal-files.md)). The limit then covers only the other races.
7. The message details carry the placed media as sub-entities, and the collection and details link to the media library, as news does.
8. The Management message details show the body as the preview players will see.
9. The message and reply dialog has two columns, as the datapad file dialog: people, title and editor on the left, the preview on the right; 1100 × 820.
10. News, datapad files and messages share one body check: the shared content Markdown part checks the body and media count, and the media library checks the placed media. Each feature maps the shared problems to its own outcomes.
11. The News, Datapads and Messages screens share one Management part that opens the media library, chooses media, and loads pictures.

## Acceptance criteria

- The message and reply dialogs use the news editor: the toolbar (bold, italic, headings, lists, insert picture or video), the media library dialog, and the preview as players will see it.
- The backend validates message bodies with the shared content Markdown rules and refuses bodies that break them, with the same error codes as news bodies.
- The message details show the body as players will see it, with pictures and the video icon, as the news details do.
- Media library removal is refused while any message uses the item.
- The player mailbox ([WEBFORM-33](legacy-features/webforms/WEBFORM-33-messages.md)) and the breached-mailbox views ([WEBFORM-12](legacy-features/webforms/WEBFORM-12-hacked-inbox.md), [WEBFORM-15](legacy-features/webforms/WEBFORM-15-hacked-outbox.md)) render bodies with the same rules; those rows deliver the player screens.
- Local and test databases are reset if the message events change. [SPEC-12](SPEC-12-greenfield-replacement.md) makes no data compatibility commitment.


## Verification

- xUnit tests cover the body rules for messages through the shared content Markdown part, and the media-in-use check for messages.
- Integration tests cover sending a message with media, a reply with media, a refused body, and a refused media removal; the existing message tests still pass.
- Management-client tests cover the message and reply dialogs with the toolbar, media insertion and preview, the details with pictures and videos, and English and Italian labels.
- Tests prove each new test fails when the behaviour is switched off.

## Not yet approved by the user

Chosen during the review of the Phase F grooming (PR #103), after the user last approved the review changes. Each point names a rule stated above.

- Saves placing the same media conflict only with its removal, so the limit of 5 tries covers only the other races.
