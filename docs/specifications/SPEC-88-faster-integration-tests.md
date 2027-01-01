# SPEC-88: Faster integration tests

## Requirement

The .NET integration tests give their answer faster, in CI and on a developer's computer, and do not grow slow again unnoticed. Every behavior that a test checks today stays checked.

Requested by the user on 2027-01-01. It is the first row of Phase H, because every later row that changes the backend waits for these tests.

## Starting point

Measured on 2027-01-01, on commit `58c39bd4`:

- The project has 3,738 test methods, which run as 5,040 tests. On 2026-12-13, after the last speed-up (pull request #87), it had 1,681 methods.
- In ten recent successful CI runs the job took between 10 and 18 minutes. In the run whose steps were read, the test step took 1,029 seconds of it. The CI machine has 4 processors and runs 2 collections at a time.
- On an 18-processor computer, without coverage, the whole run takes 358 seconds. The times of all tests added up are 1,994 seconds.

| Part of the 1,994 seconds | Tests | Share |
| --- | --: | --: |
| `Breaches` folder | 595 | 20% |
| `Api` folder | 212 | 8% |
| `Datapads` folder | 403 | 8% |
| `Workbenches` folder | 278 | 7% |
| Tests that render with Typst | 443 | 5% |
| The 30 tests that take 3 seconds or more | 30 | 10% |

- No group of tests is slow by itself: half of the tests take less than 0.28 seconds. The number of tests makes the run long, and so does the set-up of the hacking tests, which build a network, a hacker and a won challenge through the API before each check.
- About 1,350 tests, a quarter of the time, have names that suggest a plain rule: something is refused, or a number is higher or lower. This is a guess from the names. Each one must be read before it is moved.
- Some rules are checked twice. `PlantingRulesTests` already covers the difficulty of planting without a database, and integration tests check it again through the API.

## Kinds of tests

Every integration test of the folders in step 3 is read and put in one of these groups:

| Group | What it checks | What happens |
| --- | --- | --- |
| Rule | A calculation, a limit, a validation or a decision that needs no stored data | Becomes a unit test |
| Repeated | Something another test already proves | Is removed, and the other test is named |
| Wiring | That a feature uses the rule: one allowed and one refused case | Stays, once per feature and rule |
| Database | Saving, reading back, queries, projections, locks and races | Stays |
| Contract | Routes, rights, sign-in, error codes, cookies, rate limits and live updates | Stays |

- The groups and the counts per folder are recorded in this file. The list of moved and removed tests, each with the test that now covers it, is in the pull request.
- Only the slowest folder, `Breaches`, is read. Decided by the user on 2027-01-01, after the results of that folder; see [Why only one folder](#why-only-one-folder). The first plan was to read every folder, in the order of the time they take.

## Moving a rule

- The rule moves out of the service into the `Domain` or `Application` project, as a small class or function that gets its values as parameters, like `PlantingRules`. Services hold such classes; no abstract base classes are added.
- The behavior and the API do not change. A fault found on the way is reported to the user, and fixed in a change of its own.
- Before an integration test is removed, its unit test is seen to fail when the rule is broken on purpose.
- A rule is never tested by replacing Marten with a test double. What needs Marten stays an integration test.

## Faster set-up

- Tests that stay, but only need a state such as "a breached network", get it from the application services or from appended events, without playing a challenge through the API. The data must be what the product itself writes, so raw documents are not stored by hand.
- At least one test of each feature still goes the whole way through the API.
- The tests of 3 seconds or more are looked at one by one. Most of the time is in `ProjectionFailureTests` (82 seconds) and in `AdministratorSignInRateLimitTests` (37 seconds). A wait becomes shorter when the product allows it through a setting it already has. Production code gets no setting only for tests.

## Parallel parts in CI

- CI runs the integration tests in three parts, each on a machine and a PostgreSQL of its own. Whole collections go to one part, so no two machines share data. With the times above, three parts can be made equal within 1%.
- A collection that is in no list runs in the last part. A new feature folder is therefore never left out.
- A check compares the tests that ran in all parts with the tests in the project. It fails when one is missing or ran twice.
- The required check `.NET integration tests` keeps its name. It becomes a small job that passes only when all three parts and that comparison passed, so the rules of `master` do not change. GitHub skips a job when one it needs has failed, and counts a skipped required check as passed. The job therefore always runs (`if: always()`), and fails unless every job it needs ended with `success`.
- Each part uploads its coverage, and the coverage gate of [SPEC-10](SPEC-10-code-coverage.md) counts them together.
- On a developer's computer one command still runs everything.

## Keeping it fast

- Each CI run shows, on its summary page, the time of each part, the ten slowest test classes and the number of integration tests.
- A part that runs longer than 12 minutes is stopped and fails.
- The [testing strategy](../architecture/testing-strategy.md) explains the groups above with one example each, and says that a new rule gets unit tests and only its wiring gets an integration test.

## Order of the work

1. The parallel parts and the summary, which help every later pull request at once.
2. The tests of 3 seconds or more.
3. The slowest folder, `Breaches`, and the set-up of every folder.

## Acceptance criteria

- The job `.NET integration tests`, with its parts, takes at most 8 minutes in the median of five CI runs. When the numbers show that this cannot be reached, stop and ask the user before changing the target or dropping tests.
- Every moved or removed test is listed with the test that covers it.
- The combined coverage of the C# code is not lower than before the row.
- No test is skipped, and no check is made weaker, to save time.
- Five CI runs in a row pass without a failure that comes from the tests themselves.
- The card printing checks stay as they are. Waiting for a macOS machine is a limit of GitHub.

## Verification

- The times before and after are measured in the same way, in CI and on one computer, and recorded in this file.
- The required check is seen to fail with one failing test in a part, and with a part that is stopped for running too long.
- The comparison of the parts is seen to fail with one collection left out and with one in two parts.
- The handoff names the folders that were read and the number of tests in each group.

## Progress

The work is done in several pull requests, in the [order above](#order-of-the-work). The row in SPEC-22 is ticked in the last one.

| Step | State |
| --- | --- |
| 1. Parallel parts and summary | Done |
| 2. Tests of 3 seconds or more | Done; see below |
| 3. `Breaches`, and the set-up of every folder | Done; see [below](#folders) |

### Times

The times before were measured again on 2027-01-01, on commit `12a47ec9`, on the same computer as the times after.

| Measurement | Before | After steps 1 and 2 | At the end |
| --- | --: | --: | --: |
| `.NET integration tests` in CI, with its parts | 671 to 983 s, median 706 s, in eight runs | 359 to 489 s, median 477 s, in seven runs | 346 to 432 s, median 405 s, in seven runs |
| Whole run on an 18-processor computer, without coverage | 411 s, 5,040 tests | 371 s, 5,031 tests | 268 s, 5,005 tests |
| `ProjectionFailureTests` in that run | 81 s | 18 s | 13 s |
| `AdministratorSignInRateLimitTests` in that run | 32 s | 5 s | 2 s |

### Coverage

| CI run | Lines covered | Branches in the joined report | Branches, counted exactly |
| --- | --: | --: | --: |
| One integration job, before the parts | 42,129 (95.5%) | 13,940 of 16,633 (83.8%) | 13,963 of 16,639 (83.9%) |
| Three parts, with `Breaches` done | 42,129 (95.5%) | 13,892 of 16,633 (83.5%) | 13,963 of 16,639 (83.9%) |

The joined report counts branches too low. CI joins Cobertura reports, which hold only the number of covered branches of a line, so the joined number of a line is that of its best single report. When two parts cover different branches of one line, some are not counted. The more parts there are, the more this happens: 17 branches were missed with one integration job, and 65 with three parts.

Each test run also uploads a JSON report that names every branch. Joined by those names, both runs cover the same number of branches. A few branches depend on which of two saves at the same moment comes first, so the number can differ by one or two between runs. The 80% gate of CI uses lines, which are not affected.

### Tests of 3 seconds or more

Most of them start a second test host, which takes 4 to 5 seconds.

| Tests | Result |
| --- | --- |
| `ProjectionFailureTests` (9) | Share one host, emptied before each test, instead of one host each |
| `AdministratorSignInRateLimitTests` | Reading the settings is a rule, now in `RateLimitSettingsTests`; one valid and one invalid setting still start a server |
| `StorageRecordsTests.OnlyTheLatestRemovedIdsAreKept` | Gets its removed files from appended events |
| `BreachAlertRollTests` (2 restarts), `StorageLockTimeoutTests` (2), `StartUpLogsTheGameDayEndAndTheTimeZoneItUses`, `ReadinessHidesTheErrorOfACheckThatThrows`, `CommandLineTests` | Unchanged: they test a start-up, or a setting that is only read at start-up |
| `MessageLiveUpdatesTests.ConnectionClosesWhenTheSessionExpires` | Unchanged: it waits the 3 real seconds its session has left, and fewer could end the session before the connection opens |
| `ConcurrentFirstRaritiesAreNeverBothLostFromTheOrder` | Unchanged: it repeats a race five times on purpose |
| Live update tests | Unchanged: they wait for Marten, which looks for new events once a second. Looking ten times a second in the test hosts halved their time, but made the other tests about 10% slower |
| Tests that remove a saved field first, such as `StorageSavedBeforeLevelChangesWereKeptHasItsLocks` | Unchanged: 3 seconds on the Windows computer, but less than 1 in CI |
| The others | Unchanged: 3 seconds or more in one run, and mostly less than 1 in the next |

### Folders

The number of tests, with every case of a theory counted. A test that the acceptance criteria of a specification ask for stays, also when another test proves the same: before tests of a folder are removed, they are compared with the specifications of its features.

| Folder | Before | Rule, moved | Repeated, removed | Wiring | Database | Contract | After |
| --- | --: | --: | --: | --: | --: | --: | --: |
| `Breaches` | 595 | 17 | 9 | 83 | 327 | 159 | 569 |

Times of the folder on the 18-processor computer:

| `Breaches`, run alone | Time |
| --- | --: |
| Before step 3, one run | 142 s |
| With the faster set-up, median of three runs | 104 s |
| With the tests moved and removed, median of three runs | 98 s |

The times of the same tests can differ by more than a tenth between runs made at different moments.

### Why only one folder

- The target is met: the median of the CI runs is below 8 minutes.
- Moving and removing 26 tests of `Breaches` saved about 6 of 104 seconds. The faster set-up saved the time, and every folder already has it.
- Removing tests has a risk. The reviews of `Breaches` found removed tests that checked something no other test did, or that a specification asks for.

Repeated tests can therefore remain in the other folders. New tests follow the groups in the [testing strategy](../architecture/testing-strategy.md).

### Faster set-up, for every folder

- A test that only needs a won challenge gets the earlier hits from one appended event, with the actor, correlation and keystroke allowance of the product, and sends the winning key through the API. `HackingChallengePlayTests` and `BreachApiTests.ProtectedNetworkIsBreachedByAWonChallenge` still play every key through the API.
- The test hosts hash passwords with one iteration, through the setting of ASP.NET Core. A unit test checks that the product uses 100,000.
- The tests connect to `127.0.0.1` instead of `localhost`. On Windows, each new connection first waited 2 seconds for an IPv6 address that Docker does not answer on. CI runs on Linux and has its own setting.
- A test database kept from a past run is emptied before its server starts, and not only after. A server that starts ends the breaches and challenges that are over. With data of a past run, it could do so while the tests emptied the same tables, and PostgreSQL then stopped one of the two: once, all 83 tests of a collection failed. CI starts with new databases and was not affected.
