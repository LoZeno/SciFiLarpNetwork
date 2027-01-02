# SPEC-09: Event store and projections

## Decision

Use PostgreSQL 19 with Marten 10 for the durable event store and projections. PostgreSQL event streams are the source of truth; read models are rebuildable. The decision, license review, ARM64 host smoke test, projection strategy, and remaining release gates are recorded in [datastore decision](../architecture/datastore-assessment.md). Do not add RavenDB or a second datastore.

> **Changed on 2027-01-01** (backlog grooming before Phase H): a release uses PostgreSQL as a normal program on the computer, set up by the installer ([SPEC-84](SPEC-84-bundled-postgresql.md)) or supplied by the operator ([SPEC-18](SPEC-18-self-hosted-deployment.md)). The Linux container of the first decision stays for development and for [SPEC-19](SPEC-19-container-deployment.md).
>
> **Changed on 2027-01-02** (by the user): the version is 19. It was 18. [SPEC-80](SPEC-80-production-schema-changes.md#postgresql-version) says which other versions are supported.

## Step 14 acceptance criteria — provider selection

- Select a provider compatible with .NET 10 and record datastore and library redistribution licenses.
- Establish that the database image supports the approved host CPU architectures and verify a native startup on the user's Windows ARM64 Docker host.
- Define the event append/concurrency contract, projection lifecycles/freshness, offline image provisioning, and deployment risks before backend implementation.
- Keep all five application RIDs and 32-bit x86 exclusion aligned with SPEC-07.

All four criteria are satisfied by the decision and evidence in [datastore decision](../architecture/datastore-assessment.md). The successful local PostgreSQL 18.6 smoke test ran on Docker's `linux/arm64` engine. This closes provider selection; it does not claim that later product implementation or release gates are complete.

## Implementation requirements for subsequent backend/deployment work

These are product implementation and release gates, not evidence that the durable adapter already exists:

- Store immutable, replayable events with stream identity/version, explicit event and schema types, timestamps, actor/correlation metadata, and payload; atomically append with expected-version concurrency.
- Build rebuildable, idempotent projections. Specify inline/async/live consistency per use case, surface async checkpoints and errors, and support clean rebuild and failure recovery.
- Test ordering, replay, concurrency conflicts, and schema evolution with xUnit and the selected PostgreSQL/Marten integration. Rebuild, duplicate delivery and failure recovery of projections are guaranteed by Marten's async daemon ([async daemon](https://martendb.io/events/projections/async-daemon.html), [rebuilding](https://martendb.io/events/projections/rebuilding.html)), so this project does not test Marten itself. Our part is to keep every projection a pure function of its events: no clock, no other documents, no services, so a rebuild gives the same state.
- Document secure configuration, persistence, backup/restore, and upgrade procedures. Later release work must test all five approved RIDs and outbound-blocked startup. A pinned image, its offline import and its start are documented and tested in SPEC-19 only.
- Uploaded pictures and videos are kept in the media folder (`Media:RootPath`), not in the database ([SPEC-30](SPEC-30-uploaded-file-storage-review.md)). Backup and restore cover the database and the media folder together, as one set. The restore test checks that every media item recorded in the database has its file.
