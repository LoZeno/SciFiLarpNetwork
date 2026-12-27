# Event-sourced domain

The backend project dependency and folder boundaries are defined in [backend DDD structure](backend-ddd-structure.md).

## Authority and responsibilities

The append-only event history is the authoritative record of accepted domain changes. A projection, snapshot, cache, or user-interface view is derived state: it may be discarded and rebuilt, and it must never be treated as the only surviving record of a change.

The write path is:

1. A client submits a command expressing intent, not a pre-built event or a replacement entity document.
2. The application layer authenticates the actor, checks authorization and command-level input constraints, opens one Marten session, and loads each aggregate it decides on with `FetchForWriting<TAggregate>()`, which also records that stream's current version.
3. The aggregate state decides whether the requested transition is valid. The handler appends zero or more immutable domain events to the fetched streams (or starts new streams); invalid transitions append nothing.
4. One `SaveChangesAsync()` commits every appended event, every new stream, and every `Inline` projection update in a single database transaction, and only if each fetched stream is still at the version that was read. A conflict raises Marten's `ConcurrencyException` and nothing is written. The caller reloads and re-evaluates the intent; it must not blindly retry stale events.
5. Projections consume committed events in stream order and expose rebuildable query models.

Transport, authentication, persistence-provider APIs, and projection storage do not belong in domain aggregates. Command handlers use Marten directly, following the documented [command handler workflow](https://martendb.io/scenarios/command_handler_workflow.html); there is no separate provider-neutral event-store port, because PostgreSQL + Marten is the only supported store (SPEC-09).

## Commands, streams, and transaction boundaries

- Commands are explicit requests such as `RegisterCharacterForEvent`; they are not persisted and are not trusted as proof that an operation succeeded.
- An aggregate is the consistency boundary for a set of invariants that must be decided atomically. Keep aggregates small enough to avoid unrelated write conflicts. Do not prescribe an aggregate per database document or combine all LARP data into one aggregate.
- Each aggregate instance has one stable stream identifier and a monotonically increasing stream version. Sequence numbers start at 1 and are contiguous; a stream's expected version is 0 when it has no events.
- A command may append to several streams in one Marten session. The session commits all of them atomically, and the optimistic-concurrency check applies to every stream fetched with `FetchForWriting`. A rejected or conflicting commit leaves every stream unchanged. When a decision depends on a stream the command does not append to, set `AlwaysEnforceConsistency = true` on that fetched stream so a change committed to it before this commit still rejects the commit.
- `AlwaysEnforceConsistency` only re-reads the version of a stream that nothing was appended to, so it cannot see a change that commits at the same moment (two commands that each read the other's stream and write their own can both commit). When an invariant spans several streams (for example "at most one default", "no prerequisite loop", "at least one administrator"), make every command that can break it append to one shared stream, or to the stream the other command writes, so the ordinary stream version check rejects the later one. Cover each such invariant with a test that forces the two commands to overlap.
- A shared stream protects its invariant only if every writer appends to it, including future ones (imports, bulk edits, restores). Today these are: `prerequisite-graph` (every change to a skill's prerequisites), `network-default` (every default-network change; fetch it before reading which network is the default), and `administrator-roster` (every role change). A new writer of that data must append to the same stream.
- When the commands that share an invariant are many and come from players, a version conflict on a shared stream would make them fail on each other. Take the stream's row lock instead with `FetchForExclusiveWriting`, held until the session saves or is disposed, so they wait their turn; take several locks in a stable order. Where a save reads the clock does not matter in production; the overlap tests hold Make default at its clock read while it holds `network-default`, so keep that read after the lock. Today: **Make default** and the first folder or file of a Storage on the default network both lock `network-default`, so Make default always sees that first item and keeps the old default on its character ([WEBFORM-08](../specifications/legacy-features/webforms/WEBFORM-08-personal-files.md)); and a save that places a media item locks that item's stream, so two saves of one picture both succeed and only a removal of the picture conflicts with them. Take these locks through `StreamLocks`, which first sets `lock_timeout` for the session's transaction only, so a statement of that save waits at most `EventStore:LockTimeoutMilliseconds` (5000 by default) for a lock, while start-up schema changes and other sessions keep PostgreSQL's unbounded wait; then PostgreSQL aborts the transaction with `55P03`, so nothing was written. Marten throws it as `JasperFx.Events.StreamLockedException`, or, once the session holds a transaction, wraps the `55P03` in another exception; `LockTimeouts.IsLockTimeout` tells both. Storage commands answer `errors.concurrentChange` at once rather than wait again, since a second wait could outlast the web client's 15-second limit; any other request that lets it escape answers `errors.concurrentChange` (409), so the user saves again.
- Work that cannot be completed inside one session (for example, a step that waits for another actor or an external system) is not an implicit transaction. Make its consistency model and failure recovery explicit; use an idempotent process/workflow and compensating domain events where appropriate.
- Retrying a command after a concurrency conflict means reloading state and rerunning authorization and domain decisions.
- Marten does not deduplicate commands, and a commit is not idempotent: replaying one appends its events again. Make retries safe the way Marten documents: give creation commands a deterministic stream id so a repeat fails with `JasperFx.Events.ExistingStreamIdCollisionException` (Marten 10 throws the shared JasperFx type, not `Marten.Exceptions`), and let updates carry the expected stream version so a repeat fails with `JasperFx.ConcurrencyException`.
- **Client request ids** (added 2026-12-19; built by SPEC-22 row 64 and shared by every later row that names a request id). Where a specification asks for a retry to return the first result, failing the repeat is not enough, because the user would be told that someone else made their own change. These rules apply there:
  - The request id, a fingerprint of the content and the first result are saved in the same transaction as the change, so there is never one without the other.
  - Of two copies of one request at the same moment, one makes the change and both return its result.
  - An id belongs to one character, or one administrator account, and one action. The same id sent by someone else is a different request and never returns the first one's result.
  - The id is looked up before the version and every other rule of the command, but after authentication and authorization.
  - The same id with different content is refused with `errors.requestIdInUse`. Management message sends keep their own rule: the client-chosen message identifier and `errors.messageIdInUse` ([Siren API profile](siren-api-profile.md)).
  - The saved first result holds only the outcome, the identifier of the record and its version; the fingerprint cannot be read back.
  - Names, addresses, notes and bodies are never saved there, so a removed text stays only in the event history.
  - A repeat is answered from these and, where the answer shows the record, from its current data.
  - Ids are kept for 7 days, during an event or not, and then deleted by the server at start-up and once a day.
  - An edit still carries the expected version: a request with a new id and an old version is refused as stale.
  - The client keeps the id and the content of a request until it has an answer.
  - After a lost reply it repeats the request only when the user chooses the same action again with nothing changed.
  - It never repeats a request by itself, because the first one may never have arrived and the user may no longer want it.
  - Sending a message is the exception: the client never repeats it and always closes the old id first, even with nothing changed, because the files and contacts a draft points to can change elsewhere ([WEBFORM-33](../specifications/legacy-features/webforms/WEBFORM-33-messages.md)).
  - When the user does anything else with the same record or draft, such as changing the text or editing a file instead of removing it, the client first asks the server to close the old id. If the request had succeeded, the server returns its first result. If not, the id is marked as cancelled, and a late copy of the request is refused. The two can never both succeed.
  - The client then continues from that answer with a new id. After a successful edit, the next edit uses the returned version, so the user's own change never makes it stale. After a successful create, the changed content is sent as an edit of the new record, so nothing is created twice. After a successful removal, the screen says that the record was removed. A message cannot be changed or recalled, so the user is asked before a second one is sent ([WEBFORM-33](../specifications/legacy-features/webforms/WEBFORM-33-messages.md)).
  - Starting a medical analysis, or the identification of a card, is the other exception: the client starts another one under a new id without closing the old id. A late copy of the old start can still succeed, but it can only replace the character's running analysis or identification, which the player sees and can start again ([WEBFORM-06](../specifications/legacy-features/webforms/WEBFORM-06-manual-medical-analysis.md), [SPEC-63](../specifications/SPEC-63-identification-wait.md)). A command that uses up or creates anything the player keeps, such as making something at a workbench, must still close the old id.

Aggregate boundaries are chosen with each capability's invariants, not fixed prematurely for all features. Candidate areas include Account, Player, Character, Network, configurable Group and Skill catalogs, Event and its days/participation, messages and per-inbox mailbox state, news stories, personal files/datapads, and item/substance catalogs. Their final boundaries are established alongside the corresponding feature specifications. Cross-references use stable identifiers; they do not merge the glossary's distinct Account, Player, and Character concepts.

## Event contract and history integrity

Every stored event has (Marten stores these in `mt_events`; see [event storage](https://martendb.io/events/storage.html) and [event metadata](https://martendb.io/events/metadata.html)):

| Metadata | Meaning |
|---|---|
| Event ID | Globally unique identity for audit (`mt_events.id`). |
| Stream ID and version | Aggregate identity and contiguous ordering within that stream (`stream_id`, `version`). The store-wide `seq_id` is a different number and is never used as a stream version. |
| Event type name | Stable, explicit name in the `type` column, independent of the CLR type's namespace or assembly. Register every event type with `Events.AddEventType<T>()`; pin a name with `Events.MapEventType<T>("name")` when a class is renamed. |
| Occurred/recorded time | UTC instants; the domain occurrence time is carried in the payload, and the store acceptance time is Marten's `timestamp`. |
| Actor, correlation, and causation IDs | Auditable initiator (`IDocumentSession.LastModifiedBy`, stored as the event user name) and links between commands/events, nullable only for explicitly system-originated work. |
| Payload | The immutable facts needed to replay the accepted transition, without transport or projection-only fields. |

Events are append-only through normal application operations. Corrections, reversals, administrative changes, and fictional breach effects are new, auditable events; they do not edit or delete earlier facts. Event payloads must not contain plaintext passwords, session/bearer tokens, QR identity secrets, or other reusable authentication secrets. Authentication verifier storage and retention must be designed with the authentication specification rather than copied casually into projections or audit metadata.

## Replay, schema evolution, and snapshots

- Replay is performed by Marten (`FetchForWriting`, `AggregateStreamAsync`, and projections). Application code does not re-implement stream reading or sequence validation.
- Event schemas evolve as described in Marten's [events versioning](https://martendb.io/events/versioning.html) guide. Prefer non-breaking changes (a new nullable property, or a new required property with a default). A breaking change introduces a new event CLR type and registers an upcaster from the old type with `Events.Upcast<TOld, TNew>(...)` or an `EventUpcaster<TOld, TNew>` class. There is no separate numeric schema version: the stored event type name identifies the schema.
- Upcasters are deterministic, pure transformations applied when events are read. They do not rewrite stored history. Keep representative historical payload fixtures so supported event types remain replayable.
- Snapshots are optional performance hints tagged with stream identity, the exact version through which they were built, and a snapshot schema version. Replay verifies the snapshot boundary and applies only later events. A snapshot can always be discarded and reconstructed from the event history.
- Projection definitions have their own version. A rebuild starts from a clean projection generation (or isolated target), replays the committed history in order, and only publishes the new generation when it has reached its declared completion boundary.

## Projections, failures, and freshness

Projections are query-side models, not domain authorities. Each projection declares its input event types, output model, processing/checkpoint strategy, and consistency/freshness contract. The default is eventual consistency; callers that need read-your-writes behavior must be able to request or observe a checkpoint at least as recent as the command's committed stream version.

Projection application is idempotent by event identity or checkpoint position. Advance a checkpoint only after the corresponding projection update succeeds. A projection failure is observable and retains the failed position and error; it must not roll back or discard a committed event. Recovery retries an idempotent update or rebuilds into a clean generation from the durable history. Monitoring exposes the last successful checkpoint, lag/failure state, and rebuild outcome. A failed or stale projection must not be reported as fresh.

## Domain invariants and product constraints

- Account, Player, Character, and in-game network accounts remain distinct identities with explicit relationships.
- Network, Group, Skill, labels, and fictional content are configurable. No event name, invariant, seeded event, or identifier assumes a franchise-specific setting.
- Event registration/participation, message delivery/read state, ownership, authorization-sensitive operations, and any later simulated hacking effects are recorded as domain facts at the aggregate boundary that owns their invariants.
- Simulated hacking changes only explicitly authorized in-game state. It never grants access to real infrastructure, operating-system accounts, or application credentials.
- Fictional encryption and challenge difficulty are game mechanics, not real security guarantees.
- Read models used for display, search, printing, or manager workflows are derived and rebuildable. The management client sends commands through the backend; it never edits the event store directly.

## Required verification

The test suites must include:

- Aggregate tests proving valid commands emit the expected events and invalid transitions emit none.
- Optimistic-concurrency tests, per feature, proving that two commands based on one stream version cannot both commit.
- Projection tests for each projection's own logic: the state it builds from its events.

Rebuild, duplicate delivery and failure recovery of projections are guaranteed by Marten's async daemon ([async daemon](https://martendb.io/events/projections/async-daemon.html), [rebuilding](https://martendb.io/events/projections/rebuilding.html)), so this project does not test Marten itself. Our part is to keep every projection a pure function of its events: no clock, no other documents, no services, so a rebuild gives the same state.
- Upcaster tests for each registered upcaster, plus replay of stored historical payload fixtures.
- Tests that corrections append compensating facts and do not mutate prior history.

These tests verify this application's aggregates, projections, and Marten configuration; they do not re-test Marten's own storage guarantees. Aggregate and feature-invariant tests are added with their domain capabilities; this avoids introducing placeholder game behavior before its feature specification is reached.
