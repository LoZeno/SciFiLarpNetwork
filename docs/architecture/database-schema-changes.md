# Database schema changes

How the tables of the event store are created and updated ([SPEC-80](../specifications/SPEC-80-production-schema-changes.md)).

## Who changes the schema

The setting `EventStore:SchemaChanges` (environment variable `EventStore__SchemaChanges`) has two values. Without it, the environment decides.

| Value | Default in | What happens at start-up |
|---|---|---|
| `Automatic` | `Development` | The backend creates and updates the schema. |
| `Manual` | every other environment | The backend only checks the schema. When it differs, nothing is changed, the backend stops, and the message names `db-apply`. |

`--bootstrap-admin` and `--recover-admin` follow the same setting.

A new kind of stored document must be registered in `AddEventStore` (`Schema.For<T>()`, `RegisterDocumentTypes`, or a projection that creates it). Otherwise `db-apply` does not know its table. `EventStoreSettingsTests.EveryStoredDocumentIsPartOfTheSchema` checks this.

## Two PostgreSQL users

| User | Connection string | Used by | May |
|---|---|---|---|
| Runtime | `ConnectionStrings:EventStore` | The backend, `--bootstrap-admin`, `--recover-admin`, and every command not named below | Read and write data |
| Maintenance | `ConnectionStrings:EventStoreMaintenance` | `db-apply`, `db-assert`, `db-patch`, `db-dump`, `db-list`, `resources` | Own and change the schema |

Without `ConnectionStrings:EventStoreMaintenance`, those commands use `ConnectionStrings:EventStore`. Do not put the maintenance connection string in the backend's own settings: the backend never uses it, and logs a warning when it finds it in `Manual` mode. Set it only in the shell that runs the command.

`deployment/Database/prepare-database.sql` creates both users and the database. It needs `psql`, PostgreSQL 19 and a PostgreSQL superuser:

```text
psql -h localhost -U postgres -d postgres -f deployment/Database/prepare-database.sql
```

It asks for a password for each user that has none, so after a mistyped password, run it again. To pass them in instead, set the environment variables `SCIFILARP_MAINTENANCE_PASSWORD` and `SCIFILARP_RUNTIME_PASSWORD`. The names are `scifilarp_maintenance`, `scifilarp_runtime` and `scifilarpnetwork`; change them with `-v maintenance_user=...`, `-v runtime_user=...` and `-v database=...`. Running it again is safe. On a server that is not set up for UTF-8, the new database is still UTF8, and sorts text by character code and not by the rules of a language. It accepts users that exist and lets them log in, but it refuses a runtime user that is a member of another role, because it would have the rights of that role too. `database-rights.sql` beside it holds the rights, and the integration tests run that same file.

### Another version of PostgreSQL

The backend works with every version that Marten supports: for Marten 10, version 15 and later. The two scripts are guaranteed on version 19 only. On another version, make these yourself before `db-apply`:

- a database with the encoding `UTF8`. Another one refuses some text, such as accented letters, only when it is saved;
- a maintenance user, not a superuser, that owns the database, the schema `public` and everything in it;
- a runtime user with the [rights that the backend needs](../specifications/SPEC-80-production-schema-changes.md#rights-of-the-runtime-user), and with the same rights on what the maintenance user creates later (`ALTER DEFAULT PRIVILEGES`).

## Apply changes

Stop the backend and make a backup first. From the folder of the published backend, in PowerShell:

```powershell
$password = [Net.NetworkCredential]::new('', (Read-Host 'Password of the maintenance user' -AsSecureString)).Password
$password = '"' + $password.Replace('"', '""') + '"'
$env:ConnectionStrings__EventStoreMaintenance = "Host=localhost;Database=scifilarpnetwork;Username=scifilarp_maintenance;Password=$password"
./SciFiLarpNetwork.Backend db-apply
Remove-Item Env:ConnectionStrings__EventStoreMaintenance
Remove-Variable password
```

Typed this way, the password does not get into the history of the shell. On Linux or macOS:

```sh
read -rs PASSWORD
PASSWORD=$(printf '%s' "$PASSWORD" | sed 's/"/""/g')
ConnectionStrings__EventStoreMaintenance="Host=localhost;Database=scifilarpnetwork;Username=scifilarp_maintenance;Password=\"$PASSWORD\"" ./SciFiLarpNetwork.Backend db-apply
```

A password in a connection string needs the double quotes when it holds a character such as `;`, and a double quote inside it is written twice. The same goes for the runtime user in `ConnectionStrings:EventStore`.

From the source code the command is `dotnet run --project Backend/src/Host/SciFiLarpNetwork.Backend.csproj -- db-apply`. It is `db-apply`, never `--db-apply`, which starts the server. `db-assert` only tells whether the schema is up to date, and what differs.

Do not change the tables of Marten, whose names start with `mt_`, by hand. An index of your own on one of them also counts as a difference: it stops the next start, and `db-apply` removes it.

`db-apply`, and `resources` when it changes something, first checks that its user may change the schema. When it may not, for example because `ConnectionStrings:EventStoreMaintenance` is not set and the runtime user is used, it stops with a message and changes nothing. It warns when its user does not own the schema `public`, for example a superuser: the backend may then have no rights on the new tables. To give them, run `prepare-database.sql` again.

### Rebuild projections

`projections rebuild` empties tables with `TRUNCATE`, which the runtime user may not do. It is not a schema command, so give it the maintenance user in `ConnectionStrings__EventStore`, in that one shell, with the backend stopped. The same goes for `marten --reset`, which deletes all data. With another user, both stop with a message and change nothing. `projections parked`, also with `--replay`, works with the runtime user.

## Move from one user to two

A table belongs to the user that created it, and only its owner can change it. To move a database from `Automatic` to `Manual`:

1. Stop the backend and make a backup.
2. Run `prepare-database.sql` with `-v database=` and the name of the database. It gives every table, sequence and function to the maintenance user, and the runtime user its rights.
3. Run `db-apply` with the maintenance user.
4. Give the backend the runtime user in `ConnectionStrings:EventStore`, and remove `EventStore:SchemaChanges` if it was set to `Automatic`.

## A backend that starts before PostgreSQL

Outside `Development`, the backend waits while the database server cannot be reached, is still starting, or has no free connection. It tries again after 1, 2, 4, 8 and 16 seconds, then every 30 seconds. It logs each wait with the reason, such as `HostNotFound`, `ConnectionRefused` or `TimedOut`. It answers no calls until then. Any other problem, such as a wrong password, a missing database, a schema that differs or a schema change that takes too long, stops it at once. In `Development`, and for every command, one failed attempt ends the program.

## Passwords in messages

No message of the backend shows a password or a connection string. Marten's command `describe` prints every setting, so the backend refuses it.
