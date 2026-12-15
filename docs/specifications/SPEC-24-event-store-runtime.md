# SPEC-24: Durable event-store runtime

## Purpose and prerequisites

Configure the selected PostgreSQL 18 + Marten 10 event store for the .NET 10 backend and verify the Marten capabilities that later features rely on. SPEC-09 selected the provider; this specification delivers the runtime needed before the first event-sourced product feature. Follow [SPEC-08](SPEC-08-event-sourced-domain.md) and [the event-sourced domain architecture](../architecture/event-sourced-domain.md).

Marten is the event store, not an adapter behind a project-defined port. Do not wrap it in a provider-neutral stream-store abstraction or re-implement capabilities Marten already provides (event identity, stream versioning, optimistic concurrency, metadata, upcasting, projection checkpoints and rebuilds). Use the documented Marten APIs; [the Marten LLM documentation](../references/marten-llms.txt) is the reference.

This is a backend foundation, not a feature-specific aggregate or a substitute for later feature acceptance criteria. No production command may claim success using an in-memory store or mutable current-state-only persistence.

## Acceptance criteria

- Register and configure Marten 10 with PostgreSQL 18 through `AddMarten` in the backend's normal dependency injection and configuration. Database connection details are supplied securely per deployment; no connection secret is committed or logged.
- Apply the configured schema explicitly and repeatably (`IDocumentStore.Storage.ApplyAllConfiguredChangesToDatabaseAsync()`). Fail startup or readiness clearly when schema setup or database connectivity is unavailable; do not silently fall back to another store.
- Use Guid stream identity and register every event type with `Events.AddEventType<T>()` so stored event type names do not depend on CLR namespaces or assemblies.
- Enable the event metadata the domain needs (user name, correlation and causation ids). Commands attribute their events by setting `IDocumentSession.LastModifiedBy`: HTTP-originated sessions use the authenticated actor and never a client-supplied identity; system-originated work leaves it empty.
- Use `EventAppendMode.Rich` so `Inline` projections see final event versions and sequences.
- Command handlers follow Marten's [command handler workflow](https://martendb.io/scenarios/command_handler_workflow.html): load each aggregate with `FetchForWriting<TAggregate>()`, append to the returned streams, and commit with one `SaveChangesAsync()`. A `ConcurrencyException` (including `EventStreamUnexpectedMaxEventIdException`) means nothing was written; the command is rejected and may be re-evaluated from fresh state.
- Command retries are made safe as Marten documents, not with a custom receipt store: creation commands use a deterministic stream id (a repeat raises `JasperFx.Events.ExistingStreamIdCollisionException`) and updates carry the expected stream version (a repeat raises `ConcurrencyException`).
- Evolve event schemas with Marten's event type mapping and upcasting (`Events.MapEventType`, `Events.Upcast<TOld, TNew>`, `EventUpcaster<TOld, TNew>`), never by rewriting stored events. Never persist plaintext credentials, session tokens, QR authentication secrets, or other reusable secrets in events.
- Run asynchronous projections with Marten's async daemon. Each projection's lifecycle (`Inline`, `Async`, or `Live`) is chosen by its feature specification: write models that commands decide on must be `Inline` or fetched through `FetchForWriting`. Projections can be rebuilt from the event history, and a projection failure must not discard committed events.
- Make database availability and projection failure observable through the backend's health/readiness and operational diagnostics without exposing secrets or event payloads.
- An async projection that fails on an event parks that one document, Marten 10's default (`ProjectionErrorAction.Park`). The document stays at its last good state, its later events are held back, and every other document keeps moving. No event is lost. If one batch would park at least 20 documents and more than half of its documents, Marten pauses that projection instead. Every other Marten 10 default is kept too; the schema objects Marten 10 adds are created by the startup schema apply.
- Parking does not unblock write models. A projection that commands load through `FetchForWriting` (administrator roster and grants, running numbers, prerequisite graphs, default network, item composition) folds the failed event again on every fetch, so writes to that stream fail until the projection is fixed.
- A parked document is a code bug. Readiness reports Degraded and names the projection and the stream (`AddMartenParkedIdentitiesHealthCheck()`). Fix the code, start the fixed backend, then replay with Marten's command line while the backend runs: `dotnet SciFiLarpNetwork.Backend.dll projections parked` lists what is parked, and `projections parked --projection <name> --replay --all --wait 60` repairs it. Use `--discard` only to accept losing the failed event.
- The host passes its arguments to Marten's command line only when the first one is a command word, such as `projections`; a normal start and the `--bootstrap-admin` and `--recover-admin` commands do not go through it. Some commands delete data (`resources`, `marten`), so they are for a trusted operator on the backend host, like the administrator commands.
- The `projections` readiness check reports Degraded while a `DeadLetterEvent` exists, with each projection's count and newest time. Marten 10 writes one only when a parked document is discarded, but Marten 9 wrote one for every failed event, so the first start after the upgrade can already report Degraded. For those, rebuild each projection it names (`projections rebuild -p <name>`), then delete its dead letters (`DeleteWhere<DeadLetterEvent>` on the projection name, the old name for a renamed or removed projection); Marten's docs name no command that clears them.
- A subscription cannot park. If `MessageSentSubscription` meets a `MessageSent` event it cannot read, Marten pauses it and live message updates stop until the code is fixed; the messages themselves are stored and show on reload.
- Mark an event skipped (`MarkEventsAsSkipped`, honoured by `FetchForWriting` since Marten 10.2.0) only when the event itself is wrong, never automatically: a skipped event leaves every projection and aggregate.
- Preserve offline/intranet operation: runtime startup, event writes, reads, and projection work do not require a public service or package download.

## Verification

- Integration tests use the real PostgreSQL/Marten configuration. Reset state between tests with Marten's documented helpers (`IDocumentStore.Advanced.ResetAllData()`, or `IHost.ResetAllMartenDataAsync()` when async projections are running) and wait for async projections with `WaitForNonStaleProjectionDataAsync`.
- Tests prove an asynchronous projection rebuilt from history matches the incrementally built state, and that a failing projection does not discard committed events and recovers through a rebuild.
- Tests prove HTTP-originated events are attributed to the authenticated actor.
- Each feature specification adds its own aggregate, concurrency-conflict, retry, and upcaster tests. The tests verify this application's configuration and behavior; they do not re-test Marten's storage guarantees.
- CI provisions the supported PostgreSQL service for integration tests or explicitly reports a clear infrastructure failure; no test-only in-memory provider may stand in for the integration suite.
- Keep the repository's coverage thresholds, xUnit conventions, and supported-platform/offline requirements.
