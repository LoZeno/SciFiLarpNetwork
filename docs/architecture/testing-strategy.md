# Testing strategy

## Test projects and commands

Backend and Avalonia management tests use xUnit.net v3 with Microsoft Testing Platform (MTP) and the .NET 10 SDK. `global.json` selects MTP for `dotnet test`; test projects use the standard `xunit.v3` package without the VSTest SDK or Visual Studio adapter. Backend tests are separated by layer, with database-backed tests clearly identified as integration tests:

- `Backend/tests/SciFiLarpNetwork.Backend.Domain.Tests`
- `Backend/tests/SciFiLarpNetwork.Backend.Application.Tests`
- `Backend/tests/SciFiLarpNetwork.Backend.Infrastructure.Tests`
- `Backend/tests/SciFiLarpNetwork.Backend.Host.Tests`
- `Backend/tests/SciFiLarpNetwork.Backend.Integration.Tests`
- `Management/tests/SciFiLarpNetwork.Management.Tests`

The integration tests require PostgreSQL. From the repository root, start the local database service before running all .NET tests:

```powershell
docker compose up -d
dotnet test SciFiLarpNetwork.slnx --configuration Release
```

Tests that render cards with Typst carry the trait `Category=Typst`. They are the slowest integration tests, so a local run can leave them out; CI always runs them:

```powershell
dotnet test --project Backend/tests/SciFiLarpNetwork.Backend.Integration.Tests --configuration Release --filter-not-trait "Category=Typst"
```

Run them before pushing a change to card printing or card templates. A new test that renders a card needs the trait: run the integration tests with `CardPrinting__TypstPath` set to a missing file, and every test that fails needs it. A test that builds its own card-printing services reads that setting from the environment, as `TemplateSandboxTests` does, so the check finds it too.

Compose initializes separate `scifilarnetwork_dev` and `scifilarnetwork_tests` databases. The integration test fixture defaults to the test database; its connection can be overridden with `ConnectionStrings__EventStore`. Never point that setting at development or production data.

Database-backed test classes are grouped into one xUnit collection per feature folder (see `DatabaseCollections.cs`), and the collections run in parallel. `CardTemplates` has two: `CardTemplatesApiTests`, which renders most of its 52 tests with Typst, has a collection of its own, because together with the folder's service tests it would take longest and finish the run last. Each collection's test host gets its own database, named after the test database with a number (`scifilarnetwork_tests_1`, `scifilarnetwork_tests_2`, …), so collections share neither data nor projection daemons. A missing database is created, which needs the `CREATEDB` permission; databases are kept between runs and emptied when a host starts. `xunit.runner.json` runs one collection per two CPU cores (`0.5x`): 2 on the 4-core CI runner, where more starve the race tests. Beside one host per collection, up to 3 more can run at once: `ApiApplicationFactory` and a host built with `WithWebHostBuilder` in the `Api` collection, and one such host in `NetworkSignIn`. `TestDatabase` shares 90 connections, under PostgreSQL's default limit of 100, among all of them: 6 per host on up to 24 logical processors, fewer above, never below 3. Above 54 logical processors, lower `maxParallelThreads`. A new test that builds its own host in another collection raises `TestDatabase.ExtraHosts`. A new database-backed test class joins its folder's collection; a new feature folder adds a collection. Race tests block thread-pool threads at clock barriers, so the project starts with 64 pool threads (`ThreadPoolMinThreads`), and a barrier waits up to a minute for the other side of the race. A race test starts its commands with `factory.Clock.RaceAsync` (or `RaceBothAsync`), which runs each on its own thread: a command that reads the clock before its first real await would otherwise hold the test's thread at the barrier, so the other command would start only after the wait failed. A test that needs a subscription to hear what it does next waits for the subscription to run after the reset, because a reset on a busy machine can delay its start.

The same Docker Compose commands work on Windows, Linux, and macOS, with Docker selecting the native x64 or ARM64 PostgreSQL image.

Run the frontend's TypeScript tests and checks separately:

```powershell
Set-Location Frontend
npm ci
npm run check
npm run build
```

Run every Storybook story in a real browser, also from `Frontend`:

```powershell
npm run test:stories:browser:install  # once, and again after a Playwright update; needs the internet
npm run test:stories:browser
```

This browser test is separate from `npm run check`, which needs no browser. Run it after changing a story, the fake API, or Storybook's configuration; see [Browser test](react-web-client.md#browser-test).

The GitHub Actions workflow runs the .NET tests, `npm run check`, the production build (`npm run build`), the browser test, and the Storybook build (`npm run build-storybook`) on pull requests and pushes to `master`. Add tests alongside domain, event persistence/projections, MVC endpoints, UI workflows, and shared API contracts as those features are implemented.

### Integration tests in CI

CI runs the integration tests in three parts at the same time, each on a machine and a PostgreSQL of its own ([SPEC-88](../specifications/SPEC-88-faster-integration-tests.md)). A collection's trait in `DatabaseCollections.cs` names its part: `[Trait("Part", "1")]` or `[Trait("Part", "2")]`. Part 3 runs every other collection, so a new one is never left out. Move a collection to another part when the parts take clearly different times. On your computer, the normal command still runs everything; one part runs with its filter, for example `--filter-trait Part=1`.

- A part that runs longer than 12 minutes is stopped and fails.
- `.NET integration test comparison` compares the tests that ran in the parts with the tests in the project (`Backend/tests/integration-parts`), and fails when a test is missing, was skipped or ran in two parts. An integration test can therefore not be skipped in CI. Its summary page shows the time of each part, the ten slowest test classes and the number of tests.
- `.NET tests with the production database users` prepares a database with the script of [database schema changes](database-schema-changes.md), applies the schema with the published database program and starts the published backend, then runs some collections again with `SCIFILARP_TESTS_TWO_USERS=true`.
- `.NET integration tests` is the required check. It passes only when every part, the comparison and the production users passed.

### Tests with the production database users

The tests normally run as a PostgreSQL superuser, on a schema the backend makes itself. With the environment variable `SCIFILARP_TESTS_TWO_USERS` set to `true`, every test host runs as in production instead: in `Manual` mode, as the runtime user, on a schema the maintenance user applied. The tests create both users. Run the whole suite this way after changing the rights in `deployment/Database/database-rights.sql`, or how documents are stored.

## Coverage gates

CI enforces two separate gates, specified in [SPEC-10](../specifications/SPEC-10-code-coverage.md):

| Gate | What is measured | Minimum | Enforced by |
|---|---|---|---|
| C# | All production C#, by all .NET test projects together | 80% lines | ReportGenerator, after the .NET tests |
| TypeScript | All production TypeScript in `Frontend/src` | 80% statements and lines | Vitest, inside `npm run check` |

The toolbar library's own 80% gate runs in [its repository](https://github.com/LoZeno/markdown-toolbar-actions) ([SPEC-60](../specifications/SPEC-60-markdown-toolbar-library-repository.md)).

### C# gate

Each .NET test project writes its own coverage report to its `TestResults/coverage/` directory. No single project has a threshold: unit tests and integration tests cover different parts of the code, so only their combined coverage is checked. Coverage includes the `SciFiLarpNetwork.*` production assemblies and excludes test assemblies and generated code (generated-code attributes, and `.g.cs`, `.generated.cs`, and `.designer.cs` files).

To check the C# gate locally, run the .NET tests (see above), then merge the reports:

```powershell
dotnet tool restore
dotnet reportgenerator "-reports:Backend/tests/**/TestResults/coverage/*.cobertura.*.xml;Management/tests/**/TestResults/coverage/*.cobertura.*.xml" "-targetdir:coverage/dotnet" "-reporttypes:Cobertura;HtmlSummary;MarkdownSummaryGithub;TextSummary" "minimumCoverageThresholds:lineCoverage=80"
```

The command fails when combined line coverage is below 80%. It writes the combined report to `coverage/dotnet/` either way; open `summary.html` or `Summary.txt` to see coverage per assembly and class. CI runs the same command, adds the summary to the job page, and uploads all reports as the `dotnet-coverage` artifact.

### TypeScript gate

`npm run check` in `Frontend` runs the tests with coverage and fails when statement or line coverage is below 80%. Reports are written to `Frontend/coverage/`; CI uploads them as the `frontend-coverage` artifact.

## Unit test or integration test

A new rule gets unit tests, and only its wiring gets an integration test: one allowed and one refused case for each feature that uses the rule. Put the rule in the `Domain` or `Application` project, as a small class or function that gets its values as parameters, so that it can be tested without a database.

| Group | What it checks | Where it is tested | Example |
| --- | --- | --- | --- |
| Rule | A calculation, a limit, a validation or a decision that needs no stored data | Unit test | `PlantingRulesTests`: how hard planting a story is |
| Repeated | Something another test already proves | Nowhere else; do not add it | The same difficulty, checked again through the API |
| Wiring | That a feature uses the rule | Integration test, one allowed and one refused case | `AdministratorSignInRateLimitTests.InvalidRateLimitSettingStopsTheServer`; `RateLimitSettingsTests` covers the other settings and values |
| Database | Saving, reading back, queries, projections, locks and races | Integration test | `StorageRecordsTests.OnlyTheLatestRemovedIdsAreKept` |
| Contract | Routes, rights, sign-in, error codes, cookies, rate limits and live updates | Integration test | `AdministratorSignInRateLimitTests.SignInOverTheLimitIsRefused` |

Never replace Marten with a test double to make a unit test of something that needs it.

## Test design

- Keep domain tests deterministic and fast; test observable behavior and game-rule boundaries, not implementation details.
- Use xUnit.net v3 on Microsoft Testing Platform for .NET unit, integration, and backend contract tests. Keep frontend tests in the frontend's TypeScript-compatible Vitest suite.
- Integration tests own their data and service lifetime. Use the dedicated `scifilarnetwork_tests` database from the local Compose service (or an isolated test container), keep test data isolated from development and production, and never depend on credentials, DNS, or machine-specific paths beyond the documented prerequisites.
- Do not share mutable test state across concurrently executing tests. Avoid timing assumptions, public network calls, real external services, and order-dependent fixtures.
- Database-backed tests share one test host. Do not start a second host with `WithWebHostBuilder` to change a setting: it takes seconds and starts a second projection daemon on the same database. Production reads its settings once at start-up and never reloads them; do not make it reload a setting only to suit a test. Instead the test changes the options object the production code holds, through a factory method such as `factory.LimitTo` or `factory.UseMissingTypst`, and the factory restores it before the next test. A rate limiter keeps each client's limit from that client's first request, so `factory.LimitTo` moves the test to new client addresses; a network sign-in limit set after a device has signed in does not apply to that device. Only tests of start-up itself, such as an invalid setting stopping the server, and tests that must register a health check or projection at start-up (the readiness masking probe, the failing probe projection) build their own host. The latter give the host its own emptied database, so its projection daemon never shares the fixture's: one test uses `factory.HostOnItsOwnDatabaseAsync`, and several tests with the same probes share a class fixture, such as `FailingProbesFactory`, that is reset before each test. `CommandLineTests` instead runs the built host as a process, because a test server never reaches the command line; it uses the fixture's database, because only a fixture empties what an earlier run left in one.
- A test that only needs a state, such as a Storage with many removed files, gets it from the application services or from appended events, not from many requests. Append the events the product itself writes, with the same actor and correlation; never store documents by hand. At least one test of each feature still goes the whole way through the API. A challenge is played key by key in `HackingChallengePlayTests`, and once to breach a network. Every other test wins with `HackingChallengeTestData.WinAsync`, which appends the earlier hits and sends the winning key through the API.
- Each test sends its requests from its own loopback address (`factory.ClientAddress`), so rate limits filled by one test never refuse the next.
- Tests that need only printed access codes get them with `AccessCardTestData.PrintCodeAsync`, which skips Typst; only tests of the printed PDF render it.
- Exercise the persisted event source, optimistic concurrency, MVC behavior, and contracts at appropriate integration boundaries when those implementations exist. Projection rebuilds are Marten's guarantee and are not tested here (see [event-sourced domain](event-sourced-domain.md)).
- Event-sourcing test obligations are defined in [event-sourced domain](event-sourced-domain.md): PostgreSQL/Marten store and projection integration cases accompany backend persistence implementation, and aggregate transition cases accompany the relevant feature work. The provider decision is recorded in [datastore decision](datastore-assessment.md).
- Keep test data generic and franchise-neutral. Distinguish Account, Player, and Character as defined in the domain glossary.
- Tests and fixture setup must run without public internet access after their declared packages/runtime prerequisites have been prepared locally.

The coverage gates are specified in SPEC-10 and described under [Coverage gates](#coverage-gates).
