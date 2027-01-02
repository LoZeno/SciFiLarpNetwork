# SPEC-80: Database schema changes in production

## Requirement

In development the backend keeps changing its own database schema at start-up. In production it changes nothing by itself: an operator applies schema changes with a command, and that command can use a different PostgreSQL user from the one the running backend uses.

Requested by the user on 2027-01-01, during the backlog grooming before Phase H.

## Starting point

- `AddMarten` sets no `AutoCreateSchemaObjects`, so Marten's default, `CreateOrUpdate`, applies in every environment.
- `EventStoreSchemaInitializer` calls `ApplyAllConfiguredChangesToDatabaseAsync()` at every start. `--bootstrap-admin` and `--recover-admin` call it too. Marten documents that this call, like `db-apply`, migrates even under `AutoCreate.None`, so changing the setting alone would change nothing.
- The host passes its arguments to Marten's command line only when the first one is a command word. The command is therefore `db-apply`, never `--db-apply`, which would start the server normally.

## Schema mode

- A setting, `EventStore:SchemaChanges`, has two values:
  - `Automatic`: the schema is created and updated at start-up, as today (`AutoCreate.CreateOrUpdate`). `AutoCreate.All` is never used, because it can drop whole tables.
  - `Manual`: the running backend never changes the schema (`AutoCreate.None`).
- Without the setting, `Development` uses `Automatic` and every other environment uses `Manual`. A published backend with no environment set runs as `Production`, so it uses `Manual`.
- Any other value stops the start with a message that names the setting, the value and the two valid values.
- In `Manual` mode the backend checks the schema at start-up with `AssertDatabaseMatchesConfigurationAsync()`. When it differs, the backend does not start, and the message names the `db-apply` command to run. It does not print connection details.
- `--bootstrap-admin` and `--recover-admin` follow the same mode: they apply changes only in `Automatic` mode, and otherwise check and stop.

## Waiting for the database

After a restart of the computer the backend can start before PostgreSQL. Today `EventStoreSchemaInitializer` makes one attempt, and the backend ends when it fails.

- Outside `Development`, in both modes, the backend waits while the database server cannot be reached, or says that it is still starting or has no free connection. It tries again with a growing delay of at most 30 seconds, for as long as it takes, and logs that it is waiting, without connection details.
- While it waits it answers no calls, so the web client shows "server not reachable". The system's service manager counts the service as started and does not end it.
- Another error, such as a wrong password, a missing database or a schema that differs, stops it at once as before.
- In `Development`, and for the commands, one failed attempt ends the program with a clear message.

## Separate user for schema changes

- An optional connection string, `ConnectionStrings:EventStoreMaintenance`, is used only by the commands that read or change the schema: `db-apply`, `db-assert`, `db-patch`, `db-dump`, `db-list` and `resources`. Without it, they use `ConnectionStrings:EventStore`.
- The running backend never uses the maintenance connection, and logs a warning when it finds one in its own configuration in `Manual` mode: its credentials belong to the operator who runs the command, for example in an environment variable of that one shell.
- A SQL script in `deployment/Database` prepares both users on an existing PostgreSQL 19 server:
  - the **maintenance user** owns the database and its schema objects. It is not a superuser;
  - the **runtime user** may connect and has only the rights the running backend needs. `ALTER DEFAULT PRIVILEGES` for the maintenance user gives it the same rights on tables, sequences and functions that later updates create. It is not a member of any other role, whose rights it would inherit; the script refuses that. It cannot create databases or users.
- The exact rights of the runtime user are found by running the integration tests with it, not guessed. The result is recorded in this file, including whether `projections rebuild` and `projections parked --replay` work with the runtime user or need the maintenance user.
- Passwords are asked for or passed in, never written in the script.
- Tables belong to the user that created them. The documentation explains how to move a database from one user to two when switching from `Automatic` to `Manual`.

### Rights of the runtime user

Found on 2027-01-01 by running the whole integration suite as the runtime user in `Manual` mode. `deployment/Database/database-rights.sql` grants them, on what exists and, as default privileges of the maintenance user, on what `db-apply` creates later.

| On | Rights | Why |
|---|---|---|
| The database | `CONNECT` | |
| Schema `public` | `USAGE` | |
| Every table | `SELECT`, `INSERT`, `UPDATE`, `DELETE` | Events, documents and projection progress |
| Every sequence | `USAGE`, `SELECT` | The async daemon reads the event sequence itself, which `USAGE` does not allow |
| Every function | `EXECUTE` | Marten's own functions |

It has no `CREATE`, `TEMPORARY` or `TRUNCATE`. The script also takes the rights that PostgreSQL gives every user (`PUBLIC`) on the database and the schema.

- `projections rebuild` needs the maintenance user, because it empties tables with `TRUNCATE`. It is not one of the commands above, so the operator sets `ConnectionStrings:EventStore` to the maintenance user for that one command.
- `projections parked --replay` works with the runtime user.

### Found while building

- Seven kinds of stored documents, such as uploaded card templates and the contacts of a hacker, were not registered with Marten. Their tables were created on first use, so in `Manual` mode they would never have existed. They are registered now, and a unit test fails when another one is forgotten.
- Marten's command `describe` prints the whole configuration, with the database password. The backend refuses this command.

## PostgreSQL version

Decided by the user on 2027-01-02; it replaces the earlier plan to support version 18.

- Development, CI and the installer use PostgreSQL 19 only. `compose.yaml` stays on `postgres:19.0`, and CI moves from `postgres:18.6` to it. One CI job is an exception: card printing, which runs on five platforms, stays on 18, because the action that installs PostgreSQL on all of them does not offer 19 yet.
- The product supports every PostgreSQL version that Marten supports: for Marten 10, version 15 and later.
- The scripts in `deployment/Database` are guaranteed on PostgreSQL 19 only. An operator who wants to use a server of another version creates the database, the maintenance user and the runtime user, with the rights above.

## Acceptance criteria

- The mode follows the environment by default, and the setting overrides it both ways.
- In `Manual` mode, starting against an empty or outdated database changes nothing, stops, and names the command to run.
- In `Manual` mode, `db-apply` with the maintenance user prepares an empty database; the backend then starts and works with the runtime user.
- A backend started before PostgreSQL works, without being started again, once PostgreSQL answers. One with a wrong password stops at once.
- The runtime user cannot create, alter or drop a table.
- After a second `db-apply` that adds a table, the runtime user can use that table without a new grant.
- `db-apply` works from the published program as well as through `dotnet run -- db-apply`.
- No log line or error message shows a password or a full connection string.

## Verification

- Unit tests cover the mode for each environment, each override and an invalid value.
- Integration tests use two real PostgreSQL users and cover every criterion above.
- The whole integration suite passes at least once with the runtime user in `Manual` mode, and CI keeps a representative part of it.
- CI also runs the user script with `psql`, twice, and starts a published backend on the database it prepared.

How to use all this is in [database schema changes](../architecture/database-schema-changes.md).
