# SPEC-10: Minimum code coverage

## Requirement

CI enforces three separate coverage gates on hand-written production code:

| Gate | Code measured | Minimum |
|---|---|---|
| C# | All hand-written production C#, measured by all .NET test projects together | 80% line coverage |
| TypeScript | All hand-written production TypeScript in the frontend | 80% statement and 80% line coverage |
| Toolbar library | All hand-written production TypeScript in `MarkdownActions` ([SPEC-57](SPEC-57-shared-markdown-toolbar-library.md)) | 80% statement and 80% line coverage |

The gates are separate so that well-covered code in one part cannot hide poorly covered code in another. CI fails when any gate is not met.

## Acceptance criteria

- CI produces machine-readable and human-readable coverage reports for every gate and fails when any gate is below 80%.
- The C# gate applies to the combined coverage of every .NET test project (unit and integration together), not to each test project on its own.
- Only generated code and third-party code may be excluded, and exclusions are explicit and narrowly scoped.
- Every gate can be reproduced locally with the documented commands.

## Implementation

### C# gate

- Every .NET test project under `Backend/tests` and `Management/tests` collects coverage with Coverlet's MTP extension (`coverlet.MTP`) and writes Cobertura XML and JSON reports to its own `TestResults/coverage/` directory. Coverage covers the `SciFiLarpNetwork.*` production assemblies and excludes test assemblies and compiler-generated code.
- Individual test projects have no threshold.
- After the tests, ReportGenerator (pinned as a local .NET tool in `dotnet-tools.json`) merges all the reports into one and fails when the combined line coverage is below 80%. Coverlet's MTP extension cannot merge reports itself.

### TypeScript gate

- Vitest's V8 provider measures every `Frontend/src/**/*.ts` and `Frontend/src/**/*.tsx` file, excluding declaration-only `.d.ts` files, writes text, LCOV, and HTML reports to `Frontend/coverage/`, and fails when statement or line coverage is below 80%.

### Toolbar library gate

- Vitest's V8 provider measures every `MarkdownActions/src/**/*.ts` file, writes its reports to `MarkdownActions/coverage/`, and fails when statement or line coverage is below 80%.

### CI

- The `.NET unit tests` job runs every .NET test project except the integration tests and uploads their per-project reports as the `dotnet-unit-coverage` artifact.
- The `.NET integration tests` job runs the integration tests against PostgreSQL and uploads their per-project reports as the `dotnet-integration-coverage` artifact.
- The `.NET coverage` job runs after both, even when one fails. It downloads both artifacts, runs the ReportGenerator merge and gate, adds the combined summary to the job summary, and uploads the combined reports as the `dotnet-coverage` artifact.
- The `Frontend checks` job runs `npm run check`, which includes the TypeScript gate, and uploads `Frontend/coverage/` as the `frontend-coverage` artifact.
- The `Markdown actions checks` job runs `npm run check` in `MarkdownActions`, which includes the toolbar library gate, and uploads `MarkdownActions/coverage/` as the `markdown-actions-coverage` artifact.

The local commands for every gate are in [testing strategy](../architecture/testing-strategy.md#coverage-gates).
