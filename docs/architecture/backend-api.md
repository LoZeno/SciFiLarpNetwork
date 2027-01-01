# Backend API baseline

The backend is the .NET 10 ASP.NET Core MVC application in `Backend/src/Host`. It exposes API discovery, OpenAPI, durable event-store infrastructure, and local administrator authentication; feature-specific domain workflows follow the SPEC-22 order.

## Run and discover

From the repository root, start the local PostgreSQL service first. The same Compose file and commands work on Windows, Linux, and macOS with Docker Desktop or Docker Engine plus the Compose plugin:

```text
docker compose up -d
docker compose ps
```

Wait for the `postgres` service to report `healthy`, then run the backend in Development. In PowerShell:

```powershell
$env:DOTNET_ENVIRONMENT = "Development"
dotnet run --project Backend/src/Host/SciFiLarpNetwork.Backend.csproj --urls http://localhost:5080
```

On Linux or macOS shells:

```sh
DOTNET_ENVIRONMENT=Development dotnet run --project Backend/src/Host/SciFiLarpNetwork.Backend.csproj --urls http://localhost:5080
```

- `GET /api` is the Siren entry point and links to the latest version and OpenAPI description.
- `GET /api/v1` is the initial versioned entry point.
- `GET /openapi/v1.json` returns the OpenAPI document as `application/json`.
- Successful Siren resources and API errors use `application/vnd.siren+json`. Clients should send that media type in `Accept`.
- `Accept-Language` selects English (`en`) or Italian (`it`); unsupported or missing languages fall back to English.
- The [Siren API profile](siren-api-profile.md) defines relations, classes, actions, localization, and error contracts.
- `/api/v1/messages/live` is a SignalR hub for live message-list updates; clients find it through the messages collection's `urn:scifilarnetwork:rels:live-updates` link. Sent messages are announced by a Marten subscription in the async daemon, after the message's inline projection has been committed.
- `/api/v1/workbench-products/live` is the hub of the Workbench products screen ([WEBFORM-23](../specifications/legacy-features/webforms/WEBFORM-23-biochemistry-lab.md)), found through that collection's live-updates link. It sends `productsChanged`, without details, when products are made, printed, handed over or cancelled. A Marten subscription announces them, as for messages. A new connection gets one `productsChanged` at once, so a change made while it was opening is not missed.
- `/api/v1/hacking-plugs/live` is the hub of the Hacking plugs screen ([SPEC-27](../specifications/SPEC-27-hacking-plugs.md)), found through that collection's live-updates link. It sends `plugsChanged`, without details, when a plug is made, edited, used, archived or unarchived, or its card is printed. A Marten subscription announces it, as for messages. A new connection gets one `plugsChanged` at once, as for the products.
- `/api/v1/hacking-log/live` is the hub of the Hacking log screen ([SPEC-65](../specifications/SPEC-65-hacking-log.md)), found through the log's live-updates link. It sends `entriesAdded`, without details, when the log has new entries. A Marten subscription announces them, as for messages. A new connection gets one `entriesAdded` at once, as for the products.
- `/api/v1/device/live` is the player hub (`PlayerHub`, [WEBFORM-33](../specifications/legacy-features/webforms/WEBFORM-33-messages.md)), a separate SignalR hub for signed-in players; the character session, the mailbox and the news feed each lead to it with their own `urn:scifilarnetwork:rels:live-updates` link, so the relation leads to the hub of the resource that carries it. It authenticates with the device and character session cookies, by the rules of `CharacterSessionFilter` (`PlayerSessionCheck`): a registered device, a session current on it, and a device that still opens the session's network. A connection hears only bare signals with no arguments, for its own character and network: `inboxChanged` (a message sent from or delivered to its inbox, a read or hide mark, the inbox opened, closed or reopened, or its protection level changed), `storageChanged` (the protection level of its Storage changed, [SPEC-69](../specifications/SPEC-69-inbox-and-storage-protection.md)), `alertsChanged` (its character got a breach alert, has seen one, or found something by tracking, [SPEC-70](../specifications/SPEC-70-breach-alerts-and-tracking.md)) and `feedChanged` (a news story of its network written, including the network a story was moved away from, or a story read by its character, which only that character's connections hear). It also hears one of each signal as soon as it is registered, so a change committed while it was connecting is never missed. Clients only listen and reload through the API. `PlayerLiveSubscription`, a Marten subscription in the async daemon, raises the signals after the transaction is committed, at most one of each kind per character and network for each page of events. The server checks the session before each signal and at least once a minute (`PlayerConnectionSweep`), and closes the connection once it ended for any reason; ending a session that is no longer valid is recorded as the filter does, and only the cookies are left for the next API request to clear.

## Configuration and network exposure

The host loads `appsettings.json` and the selected `appsettings.{Environment}.json` file. `Development` uses the local PostgreSQL connection string in `Backend/src/Host/appsettings.Development.json`; the Compose service creates the `scifilarnetwork_dev` database and persists its data in the `postgres_data` named volume. The development credentials are local-only defaults, not production credentials.

For `Production`, `appsettings.Production.json` intentionally contains an empty `ConnectionStrings:EventStore`; the host fails startup until an operator supplies the production connection string. Set `ConnectionStrings__EventStore` in the process environment (preferably injected by the deployment's secret-management mechanism), or use another higher-priority ASP.NET Core configuration provider. Environment variables override the JSON files; for example, `ConnectionStrings__EventStore` maps to `ConnectionStrings:EventStore`. Do not put production credentials in committed settings files.

`EventStore:SchemaChanges` sets who changes the database schema: `Automatic` (the backend, at start-up; the default in `Development`) or `Manual` (an operator, with `db-apply`; the default everywhere else). Another value stops the start. `ConnectionStrings:EventStoreMaintenance` is an optional second connection string, only for the commands about the schema. See [database schema changes](database-schema-changes.md) for both, for the two PostgreSQL users, and for a backend that starts before PostgreSQL.

`EventStore:LockTimeoutMilliseconds` sets how long a save that takes a stream's row lock waits for another save's lock, 5000 by default. Today those saves are Make default, the first folder or file of a Storage on the default network, and saves that place media; the limit covers every statement of that save's transaction from the lock on, and start-up schema changes and every other session wait without a limit. A save that waits longer answers `errors.concurrentChange` and writes nothing ([event-sourced domain](event-sourced-domain.md)). A value that is not a whole number above 0 stops the server at start-up.

`Media:RootPath` sets the media folder, which holds uploaded pictures and videos in one subfolder per feature. A relative path is relative to the backend's own files; the default is `media` next to them. Files are named by their identifier only, and the backend serves them itself; never publish the folder through a web server. Back up this folder together with the database: the database records the media, the folder holds the bytes.

Uploaded bytes are kept in these places. [SPEC-30](../specifications/SPEC-30-uploaded-file-storage-review.md) records the rule: pictures and videos go in the media folder, one subfolder per feature ([SPEC-31](../specifications/SPEC-31-media-folder-layout.md)).

| Uploaded bytes | Kept in |
|---|---|
| Shared media library ([SPEC-35](../specifications/SPEC-35-shared-media-library.md)), `/api/v1/media`: pictures and videos placed in content | `Media:RootPath/{origin subfolder}/{mediaId}`; origin News: `News/` |
| Network background images ([MANAGER-11](../specifications/legacy-features/manager-tabs/MANAGER-11-networks.md)) | `Media:RootPath/NetworkImages/{imageId}` |
| Item pictures ([MANAGER-06](../specifications/legacy-features/manager-tabs/MANAGER-06-items-components.md)) | `Media:RootPath/ItemImages/{imageId}` |
| Substance pictures ([MANAGER-07](../specifications/legacy-features/manager-tabs/MANAGER-07-substances-ingredients.md)) | `Media:RootPath/SubstanceImages/{imageId}` |
| Card templates | Database, `CardTemplateContentDocument` |

`DOTNET_ENVIRONMENT` selects the environment-specific file and takes precedence over `ASPNETCORE_ENVIRONMENT`; if neither is set, the environment defaults to `Production`. `ASPNETCORE_URLS` or the `--urls` argument configures Kestrel's bind URLs. Use loopback for local development; exposing the service to a venue LAN requires an explicit LAN bind address and appropriate host firewall rules.

The PostgreSQL image supports both x64 and ARM64; Compose leaves platform selection unspecified so Docker uses the image matching the host architecture, including Windows x64/ARM64, Linux, and Apple Silicon Macs. The service binds only to loopback port `5432`; change the host port in `compose.yaml` if another local PostgreSQL instance already uses it, and update the application connection string accordingly.

Stop PostgreSQL while keeping its data with `docker compose down`. The test database is created by the initialization SQL only when PostgreSQL first initializes an empty volume. A volume that PostgreSQL 19 created cannot be read by version 18, which the product supports: reset it as below. If you already have a volume from before that script was added, create `scifilarnetwork_tests` manually or, only if you are certain all local database data can be discarded, reset the service with `docker compose down -v` followed by `docker compose up -d`. Removing the volume permanently deletes both local databases. This Compose setup is for local development and tests only, not production.

The optional `PathBase` configuration value mounts the application below a path prefix (for example, `/network`). It must be an absolute path without a trailing slash, query, or fragment; generated Siren and OpenAPI links preserve it. The API and local resources have no runtime internet dependency. OpenAPI generation, localization resources, and Siren serialization are included with the application. See [local administrator authentication](administrator-authentication.md) for bootstrap, recovery, roles, sessions, and HTTPS requirements. See [device registration](device-registration.md) for the device cookie, the device check, and its endpoints. See [network sign-in](network-sign-in.md) for character sign-in with access codes, the character-session cookie, and the game day.
