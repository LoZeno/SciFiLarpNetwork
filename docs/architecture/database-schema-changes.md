# Database schema changes

How the tables of the event store are created and updated ([SPEC-80](../specifications/SPEC-80-production-schema-changes.md)).

## Who changes the schema

The setting `EventStore:SchemaChanges` (environment variable `EventStore__SchemaChanges`) has two values. Without it, the environment decides.

| Value | Default in | What happens at start-up |
|---|---|---|
| `Automatic` | `Development` | The backend creates and updates the schema. |
| `Manual` | every other environment | The backend only checks the schema. When it differs, nothing is changed, the backend stops, and the message names `SciFiLarpNetwork.Database apply`. |

`--bootstrap-admin` and `--recover-admin` follow the same setting.

A new kind of stored document must be registered in `AddEventStore` (`Schema.For<T>()`, `RegisterDocumentTypes`, or a projection that creates it). Otherwise `apply` does not know its table. `EventStoreSettingsTests.EveryStoredDocumentIsPartOfTheSchema` checks this.

## Two PostgreSQL users

| User | Connection string | Used by | May |
|---|---|---|---|
| Runtime | `ConnectionStrings:EventStore` | The backend, `--bootstrap-admin`, `--recover-admin` | Read and write data |
| Maintenance | `ConnectionStrings:EventStoreMaintenance` | The database program | Own and change the schema |

Each program reads only its own connection string, and never falls back to the other one.

`deployment/Database/prepare-database.sql` creates both users and the database. It needs `psql`, PostgreSQL 19 and a PostgreSQL superuser:

```text
psql -h localhost -U postgres -d postgres -f deployment/Database/prepare-database.sql
```

It asks for a password for each user that has none, so after a mistyped password, run it again. To pass them in instead, set the environment variables `SCIFILARP_MAINTENANCE_PASSWORD` and `SCIFILARP_RUNTIME_PASSWORD`. The names are `scifilarp_maintenance`, `scifilarp_runtime` and `scifilarpnetwork`; change them with `-v maintenance_user=...`, `-v runtime_user=...` and `-v database=...`. Running it again is safe. On a server that is not set up for UTF-8, the new database is still UTF8, and sorts text by character code and not by the rules of a language. It accepts users that exist and lets them log in, but it refuses a runtime user that is a member of another role, because it would have the rights of that role too. `database-rights.sql` beside it holds the rights, and the integration tests run that same file.

### Another version of PostgreSQL

The backend works with every version that Marten supports: for Marten 10, version 15 and later. The two scripts are guaranteed on version 19 only. On another version, make these yourself before `apply`:

- a database with the encoding `UTF8`. Another one refuses some text, such as accented letters, only when it is saved;
- a maintenance user, not a superuser, that owns the database, the schema `public` and everything in it;
- a runtime user with the [rights that the backend needs](../specifications/SPEC-80-production-schema-changes.md#rights-of-the-runtime-user), and with the same rights on what the maintenance user creates later (`ALTER DEFAULT PRIVILEGES`).

## The database program

`SciFiLarpNetwork.Database` does all the operator's work on the database. Its project is `Backend/src/Database`. It uses the backend's own setup of Marten (`AddEventStoreMaintenance` beside `AddEventStore`), so both agree on the tables and projections.

| Command | What it does | Backend |
|---|---|---|
| `check` | Says whether the schema is up to date, and shows what differs. Changes nothing. | May run |
| `apply` | Creates or updates the schema. | Stopped |
| `rebuild <projection>...` | Rebuilds the named read models from the events. | Stopped |
| `rebuild --all` | Rebuilds every stored read model. | Stopped |
| `parked` | Lists the [parked documents](../specifications/SPEC-24-event-store-runtime.md). To try those of a projection again: `parked --projection <name> --replay --all --wait 60`; instead of `--all` it takes `--identity <id>` or `--oldest <number>`. To give up the events that fail in one of them: `parked --projection <name> --discard --identity <id>`, with `--yes` in a script. | Running |

Without a command, or with another command or option, it shows this list. `rebuild` and `parked` need an up-to-date schema; without one they change nothing and name `apply`. It ends with exit code 0 when the command succeeded, and otherwise with 1 and a message; `check` also ends with 1 when the schema differs. The other commands of Marten are not available, because some of them delete all data or print the settings. The backend has no commands for the database, and stops when it is given one.

### Publish both programs

Publish both into the same folder, so they share their libraries and are always of the same version:

```sh
dotnet publish Backend/src/Host -c Release -o published
dotnet publish Backend/src/Database -c Release -o published
```

### Settings and password

The file `database-settings.json` beside the program holds `ConnectionStrings:EventStoreMaintenance`: the server, the database and the maintenance user. The environment variable `ConnectionStrings__EventStoreMaintenance` overrides it. The program does not read the backend's `appsettings.json`.

Never write the password in the file. The program uses the first of these that gives one:

1. the connection string, for example in the environment variable;
2. the environment variable `SCIFILARP_MAINTENANCE_PASSWORD`, which `prepare-database.sql` reads too;
3. the first line of the input, when a script gives it one;
4. a question, which does not show what is typed.

Only in a connection string does a password need double quotes when it holds a character such as `;`, and a double quote inside it is written twice. The same goes for the runtime user in `ConnectionStrings:EventStore`.

### Apply changes

Stop the backend and make a backup first. From the folder of the published programs:

```text
./SciFiLarpNetwork.Database apply
```

From the source code it is `dotnet run --project Backend/src/Database -- apply`.

`apply` first checks that its user may change the schema. When it may not, for example because it is the runtime user, it stops with a message and changes nothing. It warns when its user does not own the schema `public`, for example a superuser: the backend may then have no rights on the new tables. To give them, run `prepare-database.sql` again.

Do not change the tables of Marten, whose names start with `mt_`, by hand. An index of your own on one of them also counts as a difference: `check` shows it, it stops the next start of the backend, and `apply` removes it.

### Rebuild projections

`rebuild` empties the tables of a projection with `TRUNCATE` and fills them again from the events. The runtime user may not do that, and with that user it stops and changes nothing. A wrong name stops it too, and the message lists the right ones. When a rebuild fails, its read model is not complete: solve the cause in the message and rebuild it again before you start the backend. The message also names the projections that the command did not reach; rebuild those too.

## Move from one user to two

A table belongs to the user that created it, and only its owner can change it. To move a database from `Automatic` to `Manual`:

1. Stop the backend and make a backup.
2. Run `prepare-database.sql` with `-v database=` and the name of the database. It gives every table, sequence and function to the maintenance user, and the runtime user its rights.
3. Run `SciFiLarpNetwork.Database apply`, with the name of the database in its settings.
4. Give the backend the runtime user in `ConnectionStrings:EventStore`, and remove `EventStore:SchemaChanges` if it was set to `Automatic`.

## A backend that starts before PostgreSQL

Outside `Development`, the backend waits while the database server cannot be reached, is still starting, or has no free connection. It tries again after 1, 2, 4, 8 and 16 seconds, then every 30 seconds. It logs each wait with the reason, such as `HostNotFound`, `ConnectionRefused` or `TimedOut`. It answers no calls until then. Any other problem, such as a wrong password, a missing database, a schema that differs or a schema change that takes too long, stops it at once. In `Development`, and in the database program, one failed attempt ends the program.

## Passwords in messages

No message of the two programs shows a password or a connection string. Marten's command `describe` prints every setting, so neither program offers it.
