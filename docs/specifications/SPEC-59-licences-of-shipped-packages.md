# SPEC-59: Licences of shipped packages

## Requirement

Every release carries the licence texts of all the packages it ships. Licences such as MIT, BSD-2-Clause and BSD-3-Clause allow redistribution only when their copyright notice and text come with the copy.

Requested by the user on 2026-12-21, during the review of [SPEC-57](SPEC-57-shared-markdown-toolbar-library.md) ([PR #106](https://github.com/LoZeno/SciFiLarpNetwork/pull/106)). That row added Jint (BSD-2-Clause) and Acornima (BSD-3-Clause), and showed that no release step collects the notices of any package yet.

## Scope

- The backend, the web client and the Management application, with every package that ends up in their release files, including the ones they need indirectly.
- The Management application embeds the Markdown toolbar library's bundled file, `Management/markdown-toolbar-actions/markdown-actions.js` ([SPEC-60](SPEC-60-markdown-toolbar-library-repository.md)). The library is MIT. Since version 0.1.1 ([markdown-toolbar-actions#1](https://github.com/LoZeno/markdown-toolbar-actions/pull/1)) the bundle ends with the library's own licence, then those of the `@lezer` packages inside it; the release may point to that text instead of repeating it. The library's `package:check` fails when the bundle lacks its own licence.
- Fonts, pictures and other assets under someone else's licence, when a release ships them.
- Programs a release carries beside the applications: .NET itself, Typst, the `step` tool and the Let's Encrypt tool ([SPEC-23](SPEC-23-venue-https-certificates.md)) and, in the installers, PostgreSQL and the Visual C++ runtime it needs on Windows ([SPEC-84](SPEC-84-bundled-postgresql.md)).
- Packages used only to build or test are left out.

This row comes before the first release candidate, because that is the first time anything is shipped.

The project's own licence, GPL-3.0-or-later, and the About page ([WEBFORM-37](legacy-features/webforms/WEBFORM-37-about.md)) stay as they are.

## Acceptance criteria

- The published output of each application includes a notices file with the name, version, licence and full licence text of every package it ships. This row is ticked on that output.
- The same file is later in each archive of [SPEC-16](SPEC-16-ci-build-and-packaging.md), each installer of [SPEC-87](SPEC-87-installers-release.md) and each image of [SPEC-19](SPEC-19-container-deployment.md). Those rows check it.
- The file is made from the packages that were really restored for that release, not kept by hand.
- The build fails, naming the package, when a shipped package has no licence text or a licence nobody has approved for the project.
- The file can be read with no internet access ([SPEC-21](SPEC-21-offline-intranet-operation.md)).
- Any tool added to make the file is itself recorded with its licence, as SPEC-21 asks.

## Verification

- A test or CI step compares the notices file with the packages in the published output: Jint and Acornima are in the Management application's, and React is in the web client's.
- The packaging rows (SPEC-16, SPEC-87 and SPEC-19) check that each of their files holds it.
