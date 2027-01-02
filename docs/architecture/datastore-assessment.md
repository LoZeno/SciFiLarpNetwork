# Datastore decision

## Decision

Use **PostgreSQL 19, with Marten 10 as the .NET event store and projection framework**. PostgreSQL event streams are the durable source of truth; Marten projections provide rebuildable read models. Do not add RavenDB or a second datastore.

The assessment below was made with version 18. The version has been 19 since 2027-01-02 ([SPEC-80](../specifications/SPEC-80-production-schema-changes.md#postgresql-version)).

In a release, PostgreSQL runs as a normal program on the computer: the installer sets it up ([SPEC-84](../specifications/SPEC-84-bundled-postgresql.md)), or the operator supplies a server ([SPEC-18](../specifications/SPEC-18-self-hosted-deployment.md)). This replaced the container as the way to run a release on 2027-01-01. The trial in SPEC-84 gives the evidence for each platform.

The official multi-architecture Linux container image is used for development and for the container option of [SPEC-19](../specifications/SPEC-19-container-deployment.md). There, use a compatible container engine on Linux, and Docker Desktop or another compatible runtime on Windows and macOS. The product packages Compose configuration and setup guidance, not Docker Desktop itself.

## Evidence reviewed 2026-10-31

The container evidence below is about development and SPEC-19.

- The PostgreSQL 18.6 official image publishes both `linux/amd64` and `linux/arm64` variants. Its image index was inspected directly; the selected ARM64 image digest was `sha256:9a74990a5c776ff210361b67616b347750c66c36ea0dfbb4f575d19fcc3d8437`.
- On the developer's Snapdragon X2 Elite/Windows ARM64 host, Docker Desktop reports a `linux/aarch64` engine. PostgreSQL 18.6 was started in that engine, reported `linux/arm64`, passed `pg_isready`, and answered a SQL query reporting version `18.6`.
- This verifies the immediate ARM64 development-host database path. It does not substitute for the product's later release-matrix, persistence, backup/restore, and offline smoke tests.
- Docker's official PostgreSQL image metadata lists both x86-64 and ARM64. Those Linux images can serve the five approved host/RID combinations through native Linux containers or the host's Linux-container runtime. A database image's architecture is distinct from the backend's .NET RID.
- Docker currently labels Docker Desktop for Windows Arm as **Early Access**. It works on the development host, but that status remains an operator prerequisite and release risk; do not claim a generally supported Windows ARM deployment solely from the successful local smoke test.
- Marten 10.7.0's NuGet metadata targets `net10.0` and `net11.0` and declares the `MIT` licence expression (checked 2026-12-28). PostgreSQL is under the PostgreSQL License, which permits use, modification, and redistribution subject to retaining its notices. No datastore-specific online activation or paid server license is required.
- Docker Desktop has its own terms. It is not redistributed with the product; each operator must obtain and use a suitable container runtime under its applicable terms.

## Event and projection design

- Store immutable, versioned domain events in Marten streams. Persist stream identity and version, an explicit event type name, UTC occurrence/recording times, actor/correlation/causation metadata, and replay-sufficient JSON payloads as defined by [event-sourced domain](event-sourced-domain.md).
- Append event batches atomically using Marten's expected stream version. A stale expected version is a concurrency conflict: reload the stream and re-evaluate the command, never blindly retry stale events.
- Keep projections as rebuildable C#-defined read models. Prefer Marten's projection support over hand-maintained current-state tables. Use inline projections when the command requires the updated view in the same transaction; use asynchronous projections for read views that can tolerate lag; reserve live aggregation for suitable on-demand queries.
- Every asynchronous projection must expose its checkpoint/freshness and failure state. Projection updates must be idempotent and rebuildable from the event history. Read-your-writes callers must be able to wait for or observe a checkpoint covering their committed event.
- Keep event and projection schema evolution explicit. PostgreSQL documents, projections, and snapshots are derived from event history and are not an alternate write authority.

## Licensing and offline operation

PostgreSQL and Marten have redistributable open-source licenses; preserve the required upstream notices in release artifacts. Docker Desktop is installed separately by the operator and is not included in redistributables. No runtime license activation is needed for PostgreSQL or Marten.

Provide database credentials through operator-managed configuration rather than committed defaults.

For containers (SPEC-19), offline deployment must have the exact database image available locally before startup. A prepared bundle must include or reference a locally imported image and must not silently pull from a public registry at venue runtime. Keep application-to-database traffic on a private container network, and persist database files in a named volume or explicitly selected durable host path.

Back up with PostgreSQL-supported logical or physical backup procedures and verify restoration; do not copy a live data directory as a backup. Pin a supported PostgreSQL major for each release, and for containers the image digest too. Document upgrades, and test the upgrade/restore path before changing the pinned version or image.

## Remaining product gates

The datastore decision is complete, but these are not claimed as completed product verification:

- Exercise application persistence, concurrency, backup/restore, and restart durability in automated tests. Rebuild, duplicate delivery and failure recovery of projections are guaranteed by Marten's async daemon ([async daemon](https://martendb.io/events/projections/async-daemon.html), [rebuilding](https://martendb.io/events/projections/rebuilding.html)), so this project does not test Marten itself. Our part is to keep every projection a pure function of its events: no clock, no other documents, no services, so a rebuild gives the same state.
- Build and smoke-test the full application/deployment on all five SPEC-07 RIDs, with PostgreSQL as SPEC-84 sets it up.
- Perform SPEC-21's outbound-blocked deployment test.
- Before release, include PostgreSQL's notices and provide backup/restore and upgrade instructions.
- For SPEC-19 only: pin the actual PostgreSQL image by digest, test it offline with the image already available locally, validate each host's container runtime and the image architecture, account for Docker Desktop's Early Access status on Windows ARM, and review the applicable Docker Desktop terms for the intended operator.

## Sources

- [PostgreSQL official image and architecture metadata](https://github.com/docker-library/official-images/blob/master/library/postgres)
- [PostgreSQL license](https://www.postgresql.org/about/licence/)
- [Marten 10.7.0 NuGet package and supported frameworks](https://www.nuget.org/packages/Marten/10.7.0)
- [Marten license](https://github.com/JasperFx/marten/blob/master/LICENSE)
- [Marten event store](https://martendb.io/events/)
- [Marten projections](https://martendb.io/events/projections/)
- [Docker Desktop for Windows installation, terms, and Windows Arm status](https://docs.docker.com/desktop/setup/install/windows-install/)
