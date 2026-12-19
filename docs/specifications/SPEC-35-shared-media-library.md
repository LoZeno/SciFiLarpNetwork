# SPEC-35: Shared media library


## Purpose and scope

[SPEC-30](SPEC-30-uploaded-file-storage-review.md) decision 4 says media is shared across features: content points at media by identifier (`media:<id>`), never by folder, so a news story can use a picture uploaded for a datapad, and the reverse. Today the only library is the news media library of [MANAGER-05](legacy-features/manager-tabs/MANAGER-05-news.md). This specification turns it into one media library for every feature, before datapad files ([MANAGER-08](legacy-features/manager-tabs/MANAGER-08-datapads-files.md)) and messages ([SPEC-38](SPEC-38-message-content-markdown.md)) use it.

Split from MANAGER-08 by the user on 2026-12-01. Network background images stay outside the library, because they are a network setting, not content (SPEC-30 decision 4).


## Product model

- A **media item** is a picture or a video in the shared library. It keeps every MANAGER-05 rule: a generated identifier, a name (1–128 characters, not unique), the media type, the size, the pixel size of a picture, the upload time, and the uploading administrator; the formats and limits; type detection from the first bytes; serving with the stored type, `X-Content-Type-Options: nosniff` and range requests.
- Each media item also records its **origin**: the feature it was uploaded from. The origin is one of a fixed list in code. This specification adds **News**; MANAGER-08 adds **Datapads** and SPEC-38 adds **Messages** (Italian: **Messaggi**).
- The file is kept in the origin's subfolder of the media folder (`Media:RootPath`), named by its identifier: `News/{mediaId}` for news. The origin records where an item was uploaded; it does not limit where it is used.
- Content of any feature places a media item with `![text](media:<media id>)`, with the MANAGER-05 rules for text, video options, the 10-item limit, and raw HTML. These rules move from news to a shared **content Markdown** part used by every feature.
- A media item can be removed only when no feature's current content uses it. Removing deletes the file; the history keeps the record. Each feature that places media takes part in this check; a feature added later adds its own check. The features that use media are a list of their own, apart from the upload origins: personal files use media and never upload it ([WEBFORM-08](legacy-features/webforms/WEBFORM-08-personal-files.md), row 66, added 2026-12-19).
- A use that starts while a removal is being decided never lets both succeed, as for news today.


## Acceptance criteria

- One backend media library serves every feature. The news media events, document, projection and service are replaced by shared ones; news stories use the shared library with no change in what administrators see.
- The API path is `/api/v1/media`, replacing `/api/v1/news-media`. It lists media items (optionally by origin), uploads with an origin, serves content with range requests, and removes. Readers can list and view; only administrators can upload and remove.
- The origin sent with an upload is checked against the fixed list; it never becomes part of a path by itself.
- The Management application has one **Media library** dialog (Italian: **Libreria multimediale**) listing every item, with a filter by origin (**All** and each origin). Every screen that places media opens it; an upload from a screen records that screen's origin. It shows the limits, pictures, and the video icon, as the news dialog does today.
- Removal is refused with `errors.mediaInUse` while any feature's current content uses the item.
- The shared Markdown project `Shared/SciFiLarpNetwork.NewsMarkdown` becomes `Shared/SciFiLarpNetwork.ContentMarkdown`, with its types renamed from news to content. MANAGER-05's body rules are unchanged.
- Local and test databases and media folders are reset, because the media events change. [SPEC-12](SPEC-12-greenfield-replacement.md) makes no data compatibility commitment.
- MANAGER-05, SPEC-30, SPEC-31 and the [backend API](../architecture/backend-api.md) document name the shared library and the new path.


## Decisions

Approved with the user on 2026-12-01, as points 13–16 of the MANAGER-08 proposal:

- One library for every feature; the origin is recorded and is a filter, never a limit on use.
- Removal is refused while any current content uses the item.
- One Management dialog with an origin filter, opened from every screen that places media.
- The shared Markdown project is renamed `SciFiLarpNetwork.ContentMarkdown`.

Approved with the user on 2026-12-01 when this row started:

- The origin is the `MediaOrigin` enum, starting with `News` (API name `news`); no origin is zero. A missing or unknown origin, on upload or as a list filter, is refused with `errors.invalidMediaOrigin` (400).
- The API is `/api/v1/media` (list, `?origin=` filter, upload with fields `name`, `origin`, `file`), `/api/v1/media/{id}` (remove) and `/api/v1/media/{id}/content`; `/api/v1/news-media` is removed with no alias. Siren uses the relation `urn:scifilarnetwork:rels:media`, the classes `media-collection` and `media`, and the actions `filter-media`, `upload-media` and `remove-media`.
- The events are `MediaUploaded` (with its origin), `MediaReferenced` (the feature and the content that started using the item) and `MediaRemoved`, kept in `MediaDocument` by `MediaProjection`.
- Each feature that places media registers its own in-use check; the library asks every check before a removal (composition, not a base class). News is the first.
- The Management dialog filters by **Origin** (**All** and each origin; Italian **Origine**, **Tutte**, **Notizie**), starts on **All**, and shows the origin in each row. Its labels move from `news.*` to `media.*`.


## Verification

- The existing news media and story tests pass with renamed types and the new path.
- New tests show that an upload records its origin and is stored in the origin's subfolder, that the list filters by origin, that an unknown origin is refused, and that removal is refused while a news body uses the item.
- The removal-against-first-use race test still never lets both succeed; it runs several times.
- Management-client tests cover the origin filter, uploading from the News screen with the News origin, and English and Italian labels.
- Tests prove each new test fails when the behaviour is switched off.

## Not yet approved by the user

Chosen during the review of the Phase F grooming (PR #103), after the user last approved the review changes. Each point names a rule stated above.

- The features that use media are a list of their own, apart from the upload origins.
