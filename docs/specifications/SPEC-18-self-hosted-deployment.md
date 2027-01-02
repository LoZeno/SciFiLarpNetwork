# SPEC-18: Self-hosted deployment on a normal computer

## Requirement

An operator can run the web client, the backend and the database on a normal computer acting as the host server, without a separately installed web server such as IIS or Apache. This row makes the published programs runnable from a plain folder, with settings, data, logs and backups in known places.

> **Narrowed on 2027-01-01** (backlog grooming before Phase H). Parts of this specification moved out: schema changes to [SPEC-80](SPEC-80-production-schema-changes.md), serving the web client to [SPEC-81](SPEC-81-web-client-host.md), certificates to [SPEC-23](SPEC-23-venue-https-certificates.md), archives to [SPEC-16](SPEC-16-ci-build-and-packaging.md), and the installer to [SPEC-84](SPEC-84-bundled-postgresql.md)–[SPEC-87](SPEC-87-installers-release.md).

## Starting point

- Uploaded media go to a `media` folder beside the backend's program unless `Media:RootPath` says otherwise, and the Management application reads and saves `appsettings.json` beside its program. Replacing the program folder with a new version would lose both, and an installed program may not write there.

## Programs, settings and data

- An update replaces program folders only. Nothing the operator or the applications write is kept in them.
- The backend and the web client host have a **data folder**, a setting whose default outside `Development` is a folder of the current user's local application data. An installer sets its own. The media folder, the settings and the log files are in it by default; `Media:RootPath` still overrides the media folder.
- Another data folder is named outside both the program folder and the data folder itself: with the environment variable `SCIFILARP_DATA_FOLDER`, or with the option `--data-folder`, which wins. A packaged settings file cannot name it, because an update replaces that file.
- The default depends on the user who runs the program. The database program of [SPEC-80](SPEC-80-production-schema-changes.md), commands such as `--bootstrap-admin`, and the certificate scripts of [SPEC-23](SPEC-23-venue-https-certificates.md), must therefore use the running backend's data folder, and accept the same variable and option. The option is not passed on to Marten. Every program and command says at its start which data folder it uses.
- Each program has its own subfolder in the data folder, `backend`, `database` and `web-client`, with its own settings file (`settings.json`). The backend and the web client host also keep their logs there. The backend's media folder is in `backend`. Both programs can therefore use the same data folder.
- The settings file is read after the packaged settings and before environment variables, so an operator's settings survive an update. Each archive includes a commented example for its own program: the connection string, `EventStore:SchemaChanges`, address and port for the backend, and, marked as needed only with the web client on another computer, its certificate files and `ForwardedHeaders:TrustedProxies`; the connection string without its password for the database program; the backend's address, its own addresses, ports and certificate files for the web client host.
- The web client host never reads the backend's file, which holds the database password.
- The Management application saves its settings in the user's own application data folder. The file beside the program only gives the first values, with the backend's port of [SPEC-81](SPEC-81-web-client-host.md). [SPEC-85](SPEC-85-installer-engine.md) adds a way for the installer to change the address later.
- `Development` keeps its present places.
- All programs run from a read-only folder.

## Running

- The release files hold everything but PostgreSQL: no .NET, Node.js or web server is needed.
- Starting from the archives takes these steps, and no others:
  1. have PostgreSQL ready, with a database and its user or users: on version 19 the script of [SPEC-80](SPEC-80-production-schema-changes.md) makes them, and on another version that Marten supports the operator does;
  2. write the connection string of the backend and of the database program, and choose `Manual` or `Automatic` schema changes;
  3. in `Manual` mode, run `SciFiLarpNetwork.Database apply`;
  4. create the first administrator with `--bootstrap-admin`;
  5. for other computers on the network, set up certificates;
  6. start the backend and the web client host.
- Each program stops cleanly when asked, and writes log files with a size limit besides the console.
- The documentation covers start, stop, update, logs, and what to check when something fails.
- The documentation says to keep the server's LAN address the same, with a reserved address in the router or a fixed one, because the certificate, the QR code and the registered devices depend on it.
- The documentation says to keep the server's computers from going to sleep, because neither the programs nor players' requests keep them awake.
- The documentation says the host's time zone must be the venue's: the game day of network sign-in ([SPEC-43](SPEC-43-network-sign-in.md)) follows it, and the backend logs the zone it uses at start-up.

## Updating from the archives

The steps are the same for `Manual` and `Automatic` schema changes. With several computers, the backend's is updated first, then the web client's, then every computer with the Management application.

1. close the Management applications, and stop the web client host and the backend, on every computer;
2. back up the database and the media folder, and check that the backup files are there;
3. put the new program folders in place, and keep the old ones;
4. run `SciFiLarpNetwork.Database apply`;
5. rebuild the read models the release names (see below);
6. start the backend;
7. put the new web client host and Management application in place on each computer, and start them;
8. check that the About pages and the Management applications all show the new version.

When a step fails, the operator puts back the database, the media folder and the old program folders on every computer already updated, and starts the old version. The documentation gives the commands for both ways.

## Updating stored read models

- `SciFiLarpNetwork.Database apply` changes tables. It does not change read models that are already stored, so a release that changes what a projection stores must bring them up to date.
- Such a release does one of two things: it carries a start-up step that fills in the old records, as `DeviceRegistrationBackfill` does, or it names the projections to rebuild. A file in the backend's archive lists those projections by version, so an update that skips versions rebuilds them all.
- They are rebuilt after `apply` and before the backend starts, with the command `rebuild` of [SPEC-80](SPEC-80-production-schema-changes.md). The update steps for the archives name the command.
- This row adds a check that compares the stored read models of an updated database with freshly rebuilt ones, and names every difference. A test proves it with a projection changed on purpose. No earlier release exists yet, so [SPEC-87](SPEC-87-installers-release.md) makes CI run it on a database of the release before. For a release made before that row is done, a maintainer runs the check by hand.

## Backup and restore

- Uploaded bytes are kept in two places: the database (event history and card templates) and the media folder `Media:RootPath` (pictures and videos, one subfolder per feature; see [SPEC-30](SPEC-30-uploaded-file-storage-review.md)). The documentation names both, and the backup and restore steps cover both together.
- A tested restore finds the file of every media item recorded in the database.
- The steps also name the settings file and the certificate files, and say how to keep their secrets safe.

## Acceptance criteria

- On a computer with only PostgreSQL, the steps above give a working system, with nothing else to install.
- Replacing the program folders with a newer version keeps settings, media and logs, with the default data folder and with another one.
- A command run by another user finds the backend's settings when it is given the data folder.
- Addresses, ports, data folder, media folder and credentials change without rebuilding.
- The Management application saves its settings when its program folder is read-only.
- Everything starts and runs without internet access ([SPEC-21](SPEC-21-offline-intranet-operation.md)) and without public DNS or public certificate services.
- CI starts the published programs from their folders on each platform of [SPEC-07](SPEC-07-cross-platform-support.md). [SPEC-16](SPEC-16-ci-build-and-packaging.md) repeats this with the archives, and on each Linux distribution version.

## Verification

- Tests cover the order of the settings, the data folder on each system and from the variable and the option, an update with another data folder, both programs with the same data folder, the media override, and the Management application's first start, with and without old settings beside the program.
- A test backs up and restores the database and the media folder together.
- A test follows the archive update steps in both modes, and once more with a step that fails, after which the old version runs with its old data.
