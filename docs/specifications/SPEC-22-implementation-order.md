# SPEC-22: Implementation order and agent handoff

## Purpose

This specification defines the canonical implementation sequence for the product specifications, QR/hacking cross-cutting specifications, every legacy manager tab, and every active legacy Web Forms page. It is the shared handoff point for work performed by different agents at different times.

The sequence is deliberately one task at a time. Do not start a later row while an earlier row is unchecked. A task may be completed by verifying that its acceptance criteria are already fully satisfied by previously delivered work; do not duplicate functionality merely to produce a change for that row.

## Handoff protocol

1. Read this file and inspect the repository/worktree before changing code. Do not assume prior chat history.
2. Find the **first unchecked row** in the sequence. That row is the only implementation task to start. The next agent uses the same rule.
3. Read that specification, its cited prerequisites, and `docs/architecture/domain-language-and-scope.md` in full. Treat the domain language and scope guide as a continuous product constraint: use its generic terminology, respect its included capabilities and explicit omissions, and do not add franchise assumptions or revive omitted behavior without user approval.
4. If the task is blocked by an ambiguity, conflict, unavailable dependency, or unmet acceptance criterion, do not skip it. Record the blocker in the handoff/PR and ask for a decision where needed.
5. Mark the row `[x]` only after all acceptance criteria for that specification are implemented or demonstrably satisfied, relevant tests pass, the wiki is updated (step 6), and the changes are persisted in the branch/commit/PR being handed off. Otherwise leave it `[ ]`.
6. Update the user wiki (`SciFiLarpNetwork.wiki` repository) in English and Italian: edit the pages of changed screens and views, and add pages for new ones, linked from `_Sidebar.md`. Add or update the Glossary and Glossario entries of new or changed terms ([SPEC-47](SPEC-47-wiki-glossary.md)). Screenshots match the page's language and cover every new or changed screen and dialog. The handoff names the wiki commit, or says the row has no user-visible change.
7. In the handoff, state the completed row number and spec, verification performed, any remaining limitation, and the next unchecked row. Do not mark later rows complete just because some of their code was incidentally introduced.
8. Work serially against this checklist: do not have multiple agents implement different rows concurrently. Shared domain/API changes can create hidden dependencies and invalidate the handoff state.

Roadmap status reflects verified implementation; the previous `00-legacy-analysis.md` records completed repository analysis and is discovery evidence, not an implementation task. `WEBFORM-INDEX.md` is an index, not a feature specification.

## Canonical sequence

### Phase A — repository, product constraints, architecture, and test foundation

|   # | Status | Specification                                                                              | Implementation gate                                                                                                                                                                                                                                                                        |
| --: | :----: | ------------------------------------------------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
|   1 |  [x]   | [SPEC-01 Repository and layout](SPEC-01-repository-location.md)                            | Establish the root solution and reserved source/test/deployment layout without changing the legacy repository; actual project files are added by later tasks.                                                                                                                              |
|   2 |  [x]   | [SPEC-12 Greenfield replacement](SPEC-12-greenfield-replacement.md)                        | Remove the legacy implementation tree deliberately, retain new scaffold/specs and Git history, and make no implicit data-import or compatibility commitment.                                                                                                                               |
|   3 |  [x]   | [SPEC-15 Specification-first workflow](SPEC-15-specification-first-workflow.md)            | Use SPEC-22 as the persistent first-unchecked-task and cross-session handoff record; inspect worktree and acceptance evidence for each serial task.                                                                                                                                        |
|   4 |  [x]   | [SPEC-02 Generic Sci-Fi LARP product](SPEC-02-generic-sci-fi-larp-product.md)              | Establish franchise-neutral product terminology, initial capability scope, and explicit legacy omissions before feature implementation.                                                                                                                                                    |
|   5 |  [x]   | [SPEC-03 .NET 10](SPEC-03-dotnet-10.md)                                                    | Establish the SDK-style .NET 10 project baseline.                                                                                                                                                                                                                                          |
|   6 |  [x]   | [SPEC-13 Idiomatic modern C#](SPEC-13-idiomatic-csharp.md)                                 | Establish C# language, nullable, analyzer, and formatting conventions.                                                                                                                                                                                                                     |
|   7 |  [x]   | [SPEC-14 Idiomatic TypeScript](SPEC-14-idiomatic-typescript.md)                            | Establish strict TypeScript, React, lint, and formatting conventions.                                                                                                                                                                                                                      |
|   8 |  [x]   | [SPEC-20 Application language and localization](SPEC-20-language-and-localization.md)      | Establish English-default, English/Italian resources and extensible localization conventions before UI strings proliferate.                                                                                                                                                                |
|   9 |  [x]   | [SPEC-21 Offline-capable closed-intranet operation](SPEC-21-offline-intranet-operation.md) | Establish offline-first dependency, asset, licensing, and outbound-network constraints before selecting runtime dependencies.                                                                                                                                                              |
|  10 |  [x]   | [SPEC-07 Cross-platform and architecture support](SPEC-07-cross-platform-support.md)       | Approve the six 64-bit RIDs and explicitly exclude 32-bit x86; record per-target build/publish/smoke-test evidence before release.                                                                                                                                                         |
|  11 |  [x]   | [SPEC-11 xUnit testing](SPEC-11-xunit-testing.md)                                          | Establish .NET test projects, documented test isolation, and CI execution alongside frontend checks.                                                                                                                                                                                       |
|  12 |  [x]   | [SPEC-10 Minimum code coverage](SPEC-10-code-coverage.md)                                  | Establish separate coverage reports and 80% CI thresholds for .NET lines and TypeScript statements/lines.                                                                                                                                                                                  |
|  13 |  [x]   | [SPEC-08 Event-sourced domain](SPEC-08-event-sourced-domain.md)                            | Define provider-neutral command/event/stream/projection contracts, domain invariants, replay/evolution, and recovery/test obligations.                                                                                                                                                     |
|  14 |  [x]   | [SPEC-09 Event store and projections](SPEC-09-event-store-and-projections.md)              | Select PostgreSQL + Marten, document licensing/offline deployment and projection architecture, and verify PostgreSQL starts natively on the Windows ARM64 development host; reserve integrated app, backup/restore, offline, and six-RID release tests for later backend/deployment gates. |
|  15 |  [x]   | [SPEC-05 ASP.NET Core MVC backend](SPEC-05-aspnetcore-mvc-backend.md)                      | Establish the .NET 10 MVC API, Siren hypermedia profile and contract, typed contracts, validation, stable errors, configuration, OpenAPI documentation, and contract tests; domain endpoints/authentication remain feature work.                                                           |
|  16 |  [x]   | [SPEC-04 React and TypeScript web client](SPEC-04-react-typescript-spa.md)                 | Establish the locally served SPA, Siren-aware API client/navigation, routing, localization, and UI test baseline.                                                                                                                                                                          |
|  17 |  [x]   | [SPEC-06 Avalonia management application](SPEC-06-avalonia-management-app.md)              | Establish the cross-platform administrative client, Siren-aware API integration, localization, and test baseline. Foundation is complete; feature-specific administration workflows remain part of Phase D and are not blockers for this step. The management application is not feature-complete until those workflows are delivered. |

### Phase B — shared interaction foundations

|   # | Status | Specification                                                                  | Implementation gate                                                                         |
| --: | :----: | ------------------------------------------------------------------------------ | ------------------------------------------------------------------------------------------- |
|  18 |  [x]   | [CROSSCUT-01 QR capture and identity/code scanning](CROSSCUT-01-qr-capture.md) | Scanner adapter and fallbacks are implemented and automated checks pass; physical-camera permission/performance smoke testing remains a pre-release validation gate. |
|  19 |  [x]   | [CROSSCUT-02 Theatrical hacking interaction](CROSSCUT-02-cinematic-hacking.md) | Deliver the fictional-only reusable interaction and local demo; production authority is a separate Phase G task. |

### Phase C — durable backend and administrator foundations

These cross-cutting prerequisites establish durable event-sourced writes and authenticated administrative access before any feature mutations or management workflows are implemented.

|   # | Status | Specification                                                                                 | Implementation gate                                                                                       |
| --: | :----: | --------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------- |
|  20 |  [x]   | [SPEC-24 Durable event-store runtime](SPEC-24-event-store-runtime.md)                         | Configure PostgreSQL/Marten and verify its concurrency, metadata, projection, and recovery behavior. |
|  21 |  [x]   | [SPEC-25 Local administrator authentication and authorization](SPEC-25-administrator-authentication-authorization.md) | Securely bootstrap and authenticate local administrators; authorize and audit every administrative action. |

### Phase D — administrative catalogs and event capabilities

Implement foundational catalogs before records that reference them, then implement the manager workflows that configure the game data required by player-facing features.

|   # | Status | Specification                                                                                              | Implementation gate                                                                      |
| --: | :----: | ---------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------- |
|  22 |  [x]   | [MANAGER-02 Talents and skills](legacy-features/manager-tabs/MANAGER-02-skills.md)                         | Establish configurable skills before character skill assignments.                        |
|  23 |  [x]   | [MANAGER-11 Configurable networks](legacy-features/manager-tabs/MANAGER-11-networks.md)                    | Establish generic network records before character assignment, network news, or sign-in.  |
|  24 |  [x]   | [MANAGER-01 Players and characters](legacy-features/manager-tabs/MANAGER-01-players-characters.md)         | Establish player/character administration using the configured skill and network catalogs. |
|  25 |  [x]   | [MANAGER-12 Character skills](legacy-features/manager-tabs/MANAGER-12-character-skills.md)              | Let characters pick talents and buy skills within points and prerequisites.              |
|  26 |  [x]   | [MANAGER-13 Character cards](legacy-features/manager-tabs/MANAGER-13-character-cards.md)                | Preview and export printable character cards (advanced skills on the back) with the bundled Typst default template. Verified on win-arm64; CI runs the card tests on linux-x64; the other RIDs remain a pre-release smoke-test gate. |
|  27 |  [x]   | [SPEC-29 Card templates](SPEC-29-card-templates.md)                                      | Let administrators upload, check, preview, and reset their own Typst character-card template. |
|  28 |  [x]   | [MANAGER-03 Events and participation](legacy-features/manager-tabs/MANAGER-03-events.md)                   | Establish event/day/registration and participant administration.                         |
|  29 |  [x]   | [MANAGER-04 Messages](legacy-features/manager-tabs/MANAGER-04-messages.md)                                 | Establish administrative message inspection, creation, and replies.                      |
|  30 |  [x]   | [MANAGER-05 News](legacy-features/manager-tabs/MANAGER-05-news.md)                                         | Establish network news creation, scheduling, and editing.                                |
|  31 |  [x]   | [SPEC-30 Uploaded file storage review](SPEC-30-uploaded-file-storage-review.md)                       | Decide where each existing upload feature keeps its files, and the backup rule for the media folder. |
|  32 |  [x]   | [SPEC-31 Media folder layout](SPEC-31-media-folder-layout.md)                                      | Move news media to `News/` and network images from the database to `NetworkImages/` through one media file store. |
|  33 |  [x]   | [MANAGER-06 Items and components](legacy-features/manager-tabs/MANAGER-06-items-components.md)             | Establish item catalog, composition, QR identity, and print data.                        |
|  34 |  [x]   | [SPEC-32 Item-card templates](SPEC-32-item-card-templates.md)                                      | Let administrators upload, check, preview, and reset their own Typst item-card template. |
|  35 |  [x]   | [MANAGER-07 Substances and ingredients](legacy-features/manager-tabs/MANAGER-07-substances-ingredients.md) | Establish substance/ingredient catalog, recipes/components, QR identity, and print data. |
|  36 |  [x]   | [SPEC-34 Shared copies and printing](SPEC-34-shared-copies-and-printing.md) | Replace the parallel item and substance copy and print code with one shared part before datapads print. |
|  37 |  [x]   | [SPEC-33 Ingredient and substance card templates](SPEC-33-substance-card-templates.md)          | Let administrators upload, check, preview, and reset their own Typst ingredient-card and substance-card templates. |
|  38 |  [x]   | [SPEC-35 Shared media library](SPEC-35-shared-media-library.md) | Turn the news media library into one library for every feature, with an origin filter, before datapad files use it. |
|  39 |  [x]   | [MANAGER-08 Datapads and files](legacy-features/manager-tabs/MANAGER-08-datapads-files.md)                 | Establish datapads, access codes, a sortable folder tree of Markdown files with shared media, gate levels, and printed datapad copies. |
|  40 |  [x]   | [SPEC-36 Datapad card templates](SPEC-36-datapad-card-templates.md) | Let administrators upload, check, preview, and reset their own Typst datapad-card template. |
|  41 |  [x]   | [SPEC-38 Message content Markdown](SPEC-38-message-content-markdown.md) | Move message bodies to content Markdown with shared media and the news editor. |
|  42 |  [x]   | [MANAGER-09 Character conditions](legacy-features/manager-tabs/MANAGER-09-infections.md)                   | Establish condition catalog and character assignment management.                         |
|  43 |  [x]   | [MANAGER-10 Event print management](legacy-features/manager-tabs/MANAGER-10-event-printing.md)             | Integrate event assignments with item, substance, and datapad print workflows.          |
|  44 |  [x]   | [SPEC-28 Administrator account management](SPEC-28-administrator-account-management.md)          | Add the management screen for administrator accounts and roles; switch the admin lost-race code to `errors.concurrentChange`. |
|  45 |  [x]   | [SPEC-40 Management application text fixes and shared plural texts](SPEC-40-management-text-fixes.md) | Add shared plural texts for every application, then fix the print confirmation for one card and the Conditions screen's clear-search label. |
|  46 |  [x]   | [SPEC-47 Wiki glossary](SPEC-47-wiki-glossary.md) | Add English and Italian glossary pages to the user wiki for the terms of the built Management application. |

### Phase E — Theme assets, device registration, Web Forms-derived authentication, network selection, and application shell

Theme backgrounds and colours, the character network model, and messages between inboxes come first, then device registration: every later player-facing screen runs on a registered device and opens only that device's networks. The Web Forms-derived rows are capabilities to migrate into the React SPA/backend, not a requirement to recreate ASP.NET Web Forms routes or their security behavior.

|   # | Status | Specification                                                                                                                  | Implementation gate                                                                         |
| --: | :----: | ------------------------------------------------------------------------------------------------------------------------------ | ------------------------------------------------------------------------------------------- |
|  47 |  [x]   | [SPEC-46 Theme backgrounds and colours](SPEC-46-theme-backgrounds-and-colours.md) | Ship the seven franchise-neutral SVG theme backgrounds and the theme colours in the web client and the Management application. |
|  48 |  [x]   | [SPEC-48 Character networks, inboxes, and PC/NPC](SPEC-48-character-networks-inboxes.md) | Give characters PC/NPC, several networks, and named inboxes per network in the backend and the Management application. |
|  49 |  [x]   | [SPEC-49 Messages between inboxes](SPEC-49-messages-between-inboxes.md) | Send messages between inboxes, fire and forget, delivered only between characters sharing a network; update the Management Messages screen. |
|  50 |  [x]   | [SPEC-51 Talent prerequisites, species, and character types](SPEC-51-talent-prerequisites-species-types.md) | Replace the fixed limit of 5 talents with character types that set a talent limit and a baseline talent, and species that give baseline skills; add talent prerequisites and the Gives Extra Talent flag. |
|  51 |  [x]   | [SPEC-41 Device registration](SPEC-41-device-registration.md) | Register each device for one or more networks with an administrator sign-in, and refuse every other network on that device. |
|  52 |  [ ]   | [SPEC-42 Registered devices in the Management application](SPEC-42-management-registered-devices.md) | List registered devices with their networks and unregister them. |
|  53 |  [ ]   | [WEBFORM-39 Network selection](legacy-features/webforms/WEBFORM-39-network-selection.md)                                       | Select from the device's registered, enabled networks (SPEC-41).    |
|  54 |  [ ]   | [SPEC-44 Network access cards](SPEC-44-network-access-cards.md) | Print per-event network access cards whose new access codes void the previous ones, with their card template. |
|  55 |  [ ]   | [SPEC-43 Network sign-in](SPEC-43-network-sign-in.md) | One sign-in screen for every network the device is registered for, by access card, open to Active characters registered for the current game day; replaces WEBFORM-27 to WEBFORM-30. |
|  56 |  [ ]   | [SPEC-52 Storybook for the web client](SPEC-52-storybook.md) | Add Storybook with a fake Siren API (MSW), a theme and language switcher, and stories for every state of the device registration, network selection, and network sign-in screens; later rows add stories for their screens. |
|  57 |  [ ]   | [SPEC-45 Sign-in credentials](SPEC-45-sign-in-credentials.md) | Create a username and password with an access code and sign in with them; replaces WEBFORM-03 and WEBFORM-04 and retires WEBFORM-01 and WEBFORM-02. |
|  58 |  [ ]   | [WEBFORM-26 End session](legacy-features/webforms/WEBFORM-26-end-session.md)                                                   | Invalidate authentication, character, and breach context.                                   |
|  59 |  [ ]   | [WEBFORM-38 Character home](legacy-features/webforms/WEBFORM-38-character-home.md)                                             | Deliver the authenticated character landing view and permission-aware navigation.           |
|  60 |  [ ]   | [WEBFORM-37 About and version](legacy-features/webforms/WEBFORM-37-about.md)                                                   | Display product/version metadata from the built application.                                |
|  61 |  [ ]   | [WEBFORM-05 Standalone QR reader add-on](legacy-features/webforms/WEBFORM-05-qr-reader-addon.md)                               | Complete as a useful scanner utility or retire with an explicit replacement/route decision. |

### Phase F — Web Forms-derived player-facing domain features

|   # | Status | Specification                                                                                              | Implementation gate                                                                         |
| --: | :----: | ---------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------- |
|  62 |  [ ]   | [WEBFORM-34 Contacts](legacy-features/webforms/WEBFORM-34-contacts.md)                                     | Establish character-owned contacts before message recipient selection.                      |
|  63 |  [ ]   | [WEBFORM-35 Legacy contacts list](legacy-features/webforms/WEBFORM-35-contacts-legacy.md)                  | Redirect/alias to WEBFORM-34 or explicitly retire the duplicate route.                      |
|  64 |  [ ]   | [WEBFORM-08 Personal files](legacy-features/webforms/WEBFORM-08-personal-files.md)                         | Implement character-owned files before messaging adds copy-to-files.                         |
|  65 |  [ ]   | [SPEC-39 Personal files in the Management application](SPEC-39-management-personal-files.md) | Let administrators browse and read a character's personal-file tree, read-only. |
|  66 |  [ ]   | [WEBFORM-33 Mailbox and messaging](legacy-features/webforms/WEBFORM-33-messages.md)                        | Implement inbox/outbox, compose, reply, save, delete, and read state.                       |
|  67 |  [ ]   | [WEBFORM-32 Legacy mailbox](legacy-features/webforms/WEBFORM-32-messages-legacy.md)                        | Redirect/alias to WEBFORM-33 or explicitly retire the duplicate mailbox.                    |
|  68 |  [ ]   | [WEBFORM-36 Network news feed](legacy-features/webforms/WEBFORM-36-news-feed.md)                          | Display active, correctly scoped network news.                                              |
|  69 |  [ ]   | [WEBFORM-17 Manual datapad reader](legacy-features/webforms/WEBFORM-17-manual-datapad-reader.md)          | Implement the scanner-independent access-code path.                                         |
|  70 |  [ ]   | [WEBFORM-18 QR datapad reader](legacy-features/webforms/WEBFORM-18-qr-datapad-reader.md)                  | Add datapad scanning, file selection, and list/detail navigation using CROSSCUT-01.         |
|  71 |  [ ]   | [WEBFORM-19 Identify an item](legacy-features/webforms/WEBFORM-19-identify-item.md)                       | Resolve and display allowed item data from a validated code.                                |
|  72 |  [ ]   | [WEBFORM-20 Identify a substance or ingredient](legacy-features/webforms/WEBFORM-20-identify-substance.md) | Implement skill-gated, category-scoped identification.                                      |
|  73 |  [ ]   | [WEBFORM-21 Identify a toxin or drug](legacy-features/webforms/WEBFORM-21-identify-toxin.md)              | Implement skill-gated toxin/drug identification and safe fictional framing.                 |
|  74 |  [ ]   | [WEBFORM-06 Manual medical analysis](legacy-features/webforms/WEBFORM-06-manual-medical-analysis.md)      | Implement the manual sample-code path and configured simulated result.                      |
|  75 |  [ ]   | [WEBFORM-07 QR sample medical analysis](legacy-features/webforms/WEBFORM-07-qr-medical-analysis.md)       | Add QR sample analysis using CROSSCUT-01 and server-side authorization.                     |
|  76 |  [ ]   | [WEBFORM-23 Biochemistry workbench](legacy-features/webforms/WEBFORM-23-biochemistry-lab.md)              | Implement skill-gated ingredient recipe analysis.                                           |
|  77 |  [ ]   | [WEBFORM-24 Chemistry workbench](legacy-features/webforms/WEBFORM-24-chemistry-lab.md)                    | Implement skill-gated chemical recipe analysis.                                             |
|  78 |  [ ]   | [WEBFORM-25 Technical assembly workbench](legacy-features/webforms/WEBFORM-25-technical-workbench.md)     | Implement skill-gated item assembly from catalogued components.                             |
|  79 |  [ ]   | [WEBFORM-22 In-character computer console](legacy-features/webforms/WEBFORM-22-computer-console.md)        | Integrate fictional encryption/publication and the CROSSCUT-02 presentation; defer production challenge actions to Phase G. |

### Phase G — Hacking rules, plugs, server-authoritative challenge, and simulated account intrusion

The first three rows define the configurable hacking rules and their Management application editor, update the theatrical interaction to those rules, and define plugs. The authoritative challenge consumes all three. The authoritative challenge depends on the player authentication, character, skill, network/event, administrator authorization, and durable event-store foundations delivered earlier. All routes also depend on CROSSCUT-02 presentation and the relevant underlying message/news/file capabilities. The datapad hacking row also depends on the datapad readers delivered in Phase F. Each category remains a game-only simulation.

|   # | Status | Specification                                                                                                   | Implementation gate                                                            |
| --: | :----: | --------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------ |
|  80 |  [ ]   | [SPEC-26 Hacking rules and game settings](SPEC-26-hacking-game-settings.md) | Deliver the configurable hacking rules (penalty characters, keystroke cap, duration, required hits), their backend settings, and the Management application editor. |
|  81 |  [ ]   | [CROSSCUT-04 Hacking interaction rules update](CROSSCUT-04-hacking-simulation-rules-update.md) | Update the theatrical component and local demo to the SPEC-26 rules. This amends the row 19 deliverable. |
|  82 |  [ ]   | [SPEC-27 Hacking plugs](SPEC-27-hacking-plugs.md) | Deliver guarantee and boost plugs with single-use, limited, and permanent modes, and their Management application editor. |
|  83 |  [ ]   | [CROSSCUT-03 Server-authoritative hacking challenges](CROSSCUT-03-server-authoritative-hacking-challenges.md)   | Implement durable, authorized, replay-safe challenge rules, applying the SPEC-26 rules and SPEC-27 plugs, before any production challenge consumer. |
|  84 |  [ ]   | [WEBFORM-16 Browse accounts on a breached network](legacy-features/webforms/WEBFORM-16-network-account-list.md) | List eligible targets in the selected configured network.                      |
|  85 |  [ ]   | [WEBFORM-13 Select a network account to breach](legacy-features/webforms/WEBFORM-13-hack-network-account.md)    | Challenge a selected target and establish an expiring, audited breach context. |
|  86 |  [ ]   | [WEBFORM-09 Compromised account menu](legacy-features/webforms/WEBFORM-09-hacked-account-menu.md)               | Present only supported, authorized target data categories after a breach.      |
|  87 |  [ ]   | [WEBFORM-10 Compromised contacts](legacy-features/webforms/WEBFORM-10-hacked-contacts.md)                       | Implement a clearly scoped contact view or explicitly omit it from the menu.   |
|  88 |  [ ]   | [WEBFORM-11 Compromised personal files](legacy-features/webforms/WEBFORM-11-hacked-files.md)                    | Implement the authorized file challenge, read/copy rules, and audit events.    |
|  89 |  [ ]   | [SPEC-37 Hacking datapads and datapad files](SPEC-37-datapad-hacking.md) | Gate protected datapads and encrypted datapad files behind the server-authoritative challenge in the datapad readers. |
|  90 |  [ ]   | [WEBFORM-12 Compromised incoming messages](legacy-features/webforms/WEBFORM-12-hacked-inbox.md)                 | Implement the target inbox challenge, decryption rules, and copy semantics.    |
|  91 |  [ ]   | [WEBFORM-14 News on a breached network](legacy-features/webforms/WEBFORM-14-hacked-news.md)                     | Implement protected story viewing/editing and auditable updates.               |
|  92 |  [ ]   | [WEBFORM-15 Compromised outgoing messages](legacy-features/webforms/WEBFORM-15-hacked-outbox.md)                | Implement the target outbox challenge and authorized copy semantics.           |
|  93 |  [ ]   | [SPEC-50 Remote hacking through bridges](SPEC-50-remote-hacking-bridges.md) | Let hackers with Gives Remote Hacking reach a second network through a device registered for both, with a playtested remote difficulty bonus. |

### Phase H — deployment, release packaging, and operator documentation

|   # | Status | Specification                                                                       | Implementation gate                                                                                                                |
| --: | :----: | ----------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------- |
|  94 |  [ ]   | [SPEC-18 Self-hosted deployment](SPEC-18-self-hosted-deployment.md)                 | Deliver a complete locally hosted stack for a normal computer and isolated venue LAN.                                              |
|  95 |  [ ]   | [SPEC-23 HTTPS certificates for self-hosted and venue deployments](SPEC-23-venue-https-certificates.md) | Provide automated Let's Encrypt and `step-ca` certificate provisioning and renewal options for secure venue hosting. |
|  96 |  [ ]   | [SPEC-19 Container-based hosting](SPEC-19-container-deployment.md)                  | Add optional redistributable containers/deployment artifacts without replacing self-hosting.                                       |
|  97 |  [ ]   | [SPEC-16 Cross-platform CI builds and packaging](SPEC-16-ci-build-and-packaging.md) | Build, test, smoke-test, and package the final components/database setup across the verified matrix, including offline validation and end-to-end verification of API discovery, navigation, and a representative action. |
|  98 |  [ ]   | [SPEC-17 Configuration documentation in README](SPEC-17-configuration-readme.md)    | Finish and verify operator instructions for every component, platform, language, and hosting mode.                                 |

## Continuous requirements (not separate queue entries)

- Run the existing checks and preserve the coverage thresholds from SPEC-10 for each completed implementation task; do not postpone testing until Phase G.
- Maintain English-default and English/Italian localization (SPEC-20), closed-intranet operation (SPEC-21), supported platform claims (SPEC-07), and event-sourcing rules (SPEC-08/SPEC-09) throughout every phase.
- Before the installer row (SPEC-18), a change to stored events may require recreating development databases instead of upcasting, under the SPEC-08 pre-release rule.
- Keep `docs/architecture/domain-language-and-scope.md` in mind for every implementation: preserve its canonical vocabulary, generic/configurable product identity, initial scope, and explicit omissions. If a selected feature spec conflicts with it or appears to require an omitted capability, stop and resolve the conflict before implementing.
- Update CI incrementally as projects/features are introduced; row 97 is the final cross-component packaging, release-matrix, and offline-validation completion gate, not permission to defer basic builds or tests.
- Keep the manager and Web Forms features as generic product workflows. Legacy file names and route names in this roadmap identify source behavior only; they are not required product branding or architecture.
