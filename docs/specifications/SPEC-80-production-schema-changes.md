# SPEC-80: Database schema changes in production

## Requirement

In development the backend keeps changing its own database schema at start-up. In production it changes nothing by itself: an operator applies schema changes with a separate program, which uses a different PostgreSQL user from the one the running backend uses.

Requested by the user on 2027-01-01, during the backlog grooming before Phase H. On 2027-01-02 the user decided to split the work on the database into a program of its own; it replaces the earlier plan, where the backend itself ran Marten's commands.

## Starting point

- `AddMarten` sets no `AutoCreateSchemaObjects`, so Marten's default, `CreateOrUpdate`, applies in every environment.
- `EventStoreSchemaInitializer` calls `ApplyAllConfiguredChangesToDatabaseAsync()` at every start. `--bootstrap-admin` and `--recover-admin` call it too. Marten documents that this call, like its command `db-apply`, migrates even under `AutoCreate.None`, so changing the setting alone would change nothing.
- The host passes its arguments to Marten's command line only when the first one is a command word. Those commands include some that delete all data.

## Schema mode

- A setting, `EventStore:SchemaChanges`, has two values:
  - `Automatic`: the schema is created and updated at start-up, as today (`AutoCreate.CreateOrUpdate`). `AutoCreate.All` is never used, because it can drop whole tables.
  - `Manual`: the running backend never changes the schema (`AutoCreate.None`).
- Without the setting, `Development` uses `Automatic` and every other environment uses `Manual`. A published backend with no environment set runs as `Production`, so it uses `Manual`.
- Any other value stops the start with a message that names the setting, the value and the two valid values.
- In `Manual` mode the backend checks the schema at start-up with `AssertDatabaseMatchesConfigurationAsync()`. When it differs, the backend does not start, and the message names the command to run, `SciFiLarpNetwork.Database apply`. It does not print connection details.
- `--bootstrap-admin` and `--recover-admin` follow the same mode: they apply changes only in `Automatic` mode, and otherwise check and stop.

## Waiting for the database

After a restart of the computer the backend can start before PostgreSQL. Today `EventStoreSchemaInitializer` makes one attempt, and the backend ends when it fails.

- Outside `Development`, in both modes, the backend waits while the database server cannot be reached, or says that it is still starting or has no free connection. It tries again with a growing delay of at most 30 seconds, for as long as it takes, and logs that it is waiting, without connection details.
- While it waits it answers no calls, so the web client shows "server not reachable". The system's service manager counts the service as started and does not end it.
- Another error, such as a wrong password, a missing database or a schema that differs, stops it at once as before.
- In `Development`, and in the database program, one failed attempt ends the program with a clear message.

## The database program

A second program, `SciFiLarpNetwork.Database`, does all the operator's work on the database. It uses the backend's own setup of Marten, from the same DLLs, so both always agree on the tables and projections.

| Command | What it does | Backend |
|---|---|---|
| `check` | Says whether the schema is up to date, and shows what differs. Changes nothing. | May run |
| `apply` | Creates or updates the schema. | Stopped |
| `rebuild <projection>...` or `rebuild --all` | Rebuilds stored read models from the events. | Stopped |
| `parked` | Lists the parked documents of [SPEC-24](SPEC-24-event-store-runtime.md), and replays or discards them with the options of Marten's `projections parked`. | Running |

- It has no other commands. Without a command, or with an unknown command or option, it shows this list and ends with exit code 1. Marten's own command line is not reachable, so none of its commands can delete the data or print the settings.
- It starts no web server and none of the backend's background work.
- Every command ends with exit code 0 when it succeeded, and otherwise with 1 and one clear message without a stack trace. `check` also ends with 1 when the schema differs.
- `apply` and `rebuild` first check that the user has the rights they need, and otherwise change nothing. `rebuild` and `parked` also check that the schema is up to date. When `rebuild` fails, it names the projections that it did not reach. `apply` warns when its user does not own the schema.
- The backend no longer has Marten's command line. Started with a command word, it stops with a message that names the database program. `--bootstrap-admin` and `--recover-admin` stay in the backend: they write data as the runtime user.

### Settings

- The database program has its own settings file, `database-settings.json`, and never reads the backend's `appsettings.json`. The backend never reads the file of the database program.
- Its one connection string is `ConnectionStrings:EventStoreMaintenance`, for the maintenance user. It is required: the program never falls back to the connection string of the backend. An environment variable overrides the file.
- The packaged file holds the server, the database and the user name, but no password, and the documentation says never to add one. The program takes the password from the first of these that gives one: the connection string, the environment variable `SCIFILARP_MAINTENANCE_PASSWORD`, the first line of redirected input, or a hidden question. A password is never a program argument.

### Publishing

- Both programs are published into the same folder and share the DLLs there, so they are always of the same version and the second one adds little to the size.

## Separate user for schema changes

- The running backend knows only `ConnectionStrings:EventStore`, the runtime user.
- A SQL script in `deployment/Database` prepares both users on an existing PostgreSQL 19 server:
  - the **maintenance user** owns the database and its schema objects. It is not a superuser;
  - the **runtime user** may connect and has only the rights the running backend needs. `ALTER DEFAULT PRIVILEGES` for the maintenance user gives it the same rights on tables, sequences and functions that later updates create. It is not a member of any other role, whose rights it would inherit; the script refuses that. It cannot create databases or users.
- The exact rights of the runtime user are found by running the integration tests with it, not guessed. The result is recorded in this file, including whether rebuilding projections and replaying parked documents need the maintenance user.
- Passwords are asked for or passed in, never written in the script.
- Tables belong to the user that created them. The documentation explains how to move a database from one user to two when switching from `Automatic` to `Manual`.

### Rights of the runtime user

Found on 2027-01-01 by running the whole integration suite as the runtime user in `Manual` mode. `deployment/Database/database-rights.sql` grants them, on what exists and, as default privileges of the maintenance user, on what `apply` creates later.

| On | Rights | Why |
|---|---|---|
| The database | `CONNECT` | |
| Schema `public` | `USAGE` | |
| Every table | `SELECT`, `INSERT`, `UPDATE`, `DELETE` | Events, documents and projection progress |
| Every sequence | `USAGE`, `SELECT` | The async daemon reads the event sequence itself, which `USAGE` does not allow |
| Every function | `EXECUTE` | Marten's own functions |

It has no `CREATE`, `TEMPORARY` or `TRUNCATE`. The script also takes the rights that PostgreSQL gives every user (`PUBLIC`) on the database and the schema.

- `rebuild` needs the maintenance user, because it empties tables with `TRUNCATE`.
- `parked` also works with the rights of the runtime user, but the database program always uses the maintenance user.

### Found while building

- Seven kinds of stored documents, such as uploaded card templates and the contacts of a hacker, were not registered with Marten. Their tables were created on first use, so in `Manual` mode they would never have existed. They are registered now, and a unit test fails when another one is forgotten.
- Marten's command `describe` prints the whole configuration, with the database password. Neither program offers it.

## PostgreSQL version

Decided by the user on 2027-01-02; it replaces the earlier plan to support version 18.

- Development, CI and the installer use PostgreSQL 19 only. `compose.yaml` stays on `postgres:19.0`, and CI moves from `postgres:18.6` to it. One CI job is an exception: card printing, which runs on five platforms, stays on 18, because the action that installs PostgreSQL on all of them does not offer 19 yet.
- The product supports every PostgreSQL version that Marten supports: for Marten 10, version 15 and later.
- The scripts in `deployment/Database` are guaranteed on PostgreSQL 19 only. An operator who wants to use a server of another version creates the database, the maintenance user and the runtime user, with the rights above.

## Acceptance criteria

- The mode follows the environment by default, and the setting overrides it both ways.
- In `Manual` mode, starting against an empty or outdated database changes nothing, stops, and names the command to run.
- In `Manual` mode, `apply` prepares an empty database; the backend then starts and works with the runtime user.
- A backend started before PostgreSQL works, without being started again, once PostgreSQL answers. One with a wrong password stops at once.
- The runtime user cannot create, alter or drop a table.
- After a second `apply` that adds a table, the runtime user can use that table without a new grant.
- `apply` works from the published folder as well as through `dotnet run`.
- `rebuild` brings back a stored read model that was deleted, and `parked` replays a document while the backend runs.
- The database program refuses every other command, and the backend refuses every command word.
- The backend ignores the settings of the database program, and the database program ignores those of the backend.
- No log line or error message shows a password or a full connection string.

## Verification

- Unit tests cover the mode for each environment, each override and an invalid value.
- Integration tests use two real PostgreSQL users and cover every criterion above.
- The whole integration suite passes at least once with the runtime user in `Manual` mode, and CI keeps a representative part of it.
- CI also runs the user script with `psql`, twice, and starts a published backend on the database it prepared.

How to use all this is in [database schema changes](../architecture/database-schema-changes.md).
