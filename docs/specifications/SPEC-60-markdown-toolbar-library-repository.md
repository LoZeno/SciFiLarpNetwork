# SPEC-60: Markdown toolbar library in its own repository

## Purpose and scope

Move the Markdown toolbar library of [SPEC-57](SPEC-57-shared-markdown-toolbar-library.md) from the `MarkdownActions` folder to a repository of its own, and publish it on npm for others to use. Work on its rules then no longer holds up the work on this repository.

Requested by the user on 2026-12-21, during the review of [PR #106](https://github.com/LoZeno/SciFiLarpNetwork/pull/106). On 2026-12-22 the user brought it forward from [future work](SPEC-22-implementation-order.md#future-work), because another project with a Markdown editor wants the library, and settled the [decisions](#decisions) below. It is row 69 of [SPEC-22](SPEC-22-implementation-order.md).

The library is [LoZeno/markdown-toolbar-actions](https://github.com/LoZeno/markdown-toolbar-actions), published on npm as `markdown-toolbar-actions`.

Players and administrators see no change from the move itself. The fixes of the [known limits](#known-limits-to-take-up) come after it, in the new repository.

## What moves

- The `MarkdownActions` folder: source, tests, shared cases, bundled file, build script and README, with its Git history.
- Its CI job, its Dependabot entry and its coverage gate ([SPEC-10](SPEC-10-code-coverage.md)).
- The rules of the toolbar in SPEC-57, as documentation of the library. SPEC-57 stays here as the record of why the library exists.

## What stays here

- The wiring of both applications and its tests.
- `MarkdownToolbarScript` in the Management application, which runs the bundled file with Jint.
- The .NET test that runs the shared cases through Jint, and the one that compares the library's parser with the server's Markdig pipeline. Both need code that lives here, so they need the shared cases of the version in use.
- A web client test that runs the same shared cases through the installed package, with the parser the web client resolves.

## What this repository changed

| Before the move | Now |
| --- | --- |
| `Frontend/package.json` pointed to `file:../MarkdownActions` | It names an exact version from npm |
| `npm run setup` and `npm run setup:ci` installed the library's packages first | Plain `npm ci` is enough, so both are gone |
| The Management project embedded `MarkdownActions/bundle/markdown-actions.js` | It embeds `Management/markdown-toolbar-actions/markdown-actions.js`, a copy of the same version's bundled file |
| The Management tests read `MarkdownActions/tests/cases.json` | They read `Management/markdown-toolbar-actions/cases.json`, the cases of the same version |
| CI, Dependabot, `.gitattributes` and `.sonarcloud.properties` named the folder | The library's job and Dependabot entry are gone; the other entries name the copy |
| The README and the architecture documents described the folder | They point to the new repository |

`npm run markdown-toolbar:copy` in `Frontend` copies the bundled file, the cases, the licence and `package.json` from the installed package to `Management/markdown-toolbar-actions`. `npm run markdown-toolbar:check`, part of the web client's `npm run check`, fails when the copy differs, so both applications always use the same version.

The CodeQL scan (`.github/workflows/codeql.yml`) leaves the copy out, through `.github/codeql/codeql-config.yml`: its alerts would be about the third-party parser inside it. The library's own source is scanned in its repository. This needs GitHub's CodeQL default setup to stay off, because it cannot leave folders out and blocks the results of the workflow.

The bundled file holds the parser it was built with, while the web client resolves the parser from its own lockfile. So a web client test runs every shared case through the installed package as well: when a parser update in the web client changes a result, it fails, as the Jint test does for the Management application.

## Decisions

Settled by the user on 2026-12-22:

| Question | Decision |
| --- | --- |
| When does it start? | Now, because another project with a Markdown editor wants the library. |
| Which licence does the published package have? This project is GPL-3.0-or-later, which few editors can include. | MIT, like the parser it is built on. |
| What are the repository and the package called? | `markdown-toolbar-actions` for both; `markdown-actions` was taken on npm. |
| How does the Management application get the bundled file and the cases? | The npm package holds both. A copy is committed here, so the .NET build still needs no Node, and CI fails when the copy differs from the version the web client uses. |
| Who publishes a version, and how? | The Release workflow of the new repository, when a `v<version>` tag is pushed, through npm trusted publishing (OIDC, no stored token). It only stages the version; a maintainer approves it with two-factor authentication. Decided after npm announced that tokens which bypass two-factor authentication can no longer publish from January 2027. |

## Known limits to take up

SPEC-57 names these limits. The first is an open note from the review of PR #106; the user decided on 2026-12-21 that it is fixed after the move. The move names them all in the library's README; each is fixed there later, with new cases.

### Lines that a list item held, when it loses its marker

Taking away the marker of an item, or making the item a heading, leaves the lines it held without an item. Those that start with four or more spaces are then read as code, although the writer pressed a button on another line:

| Text, with the caret in `a` | Button | Result today |
| --- | --- | --- |
| `- a`, then `    - b` | Heading | `## a`, and `    - b` is shown as code |
| `- a`, a blank line, then `    more` | Bulleted list | `a`, and `    more` is shown as code |

The toolbar did the same before SPEC-57. The reviewer suggests giving such lines at most three spaces, as the library already does for the selected lines that lose their marker, and leaving out lines that were code before the press. A line with fewer spaces no longer tells how many it had, so a second press may not give the original text back.

### The others

- In a numbered list nested by only two spaces, Markdown reads the third level as words of the item above. Heading on such a line makes the next one code. Before SPEC-57 the press only added a visible `##`.
- Beside asterisks that are text, as in `2*3`, a second press at a caret can pair an empty mark with one of them.
- Bold or Italic can do nothing when the selection starts or ends inside a word, or beside an emoji, and an asterisk that is text stands close by, as with only `edits*,` selected in `credits*,`.
- Bold or Italic on one of two styled words with nothing between them, as in `*Kira**Go*`, can do nothing.
- A style started right after a word, before the space, shows its asterisks until Bold or Italic is pressed again. The same can happen around a single emoji or symbol between two bold or italic words.
- With the caret right between styled words that touch each other, as in `***Vex****Vex*`, or right after a backslash, a second press does not always take the marks away.
- In a list nested with tabs that has blank lines, two presses of a list button bring the nested items back at the top level, as before SPEC-57: the library counts a tab as one space when it keeps such an item from becoming code.
- In a list with blank lines and items nested by four spaces, two presses bring a nested item back with three spaces, and a third level comes back on the second.
- When one item in the middle of a numbered list becomes a bullet, Markdown reads the next number as words of that bullet.

## Acceptance criteria

- The library has its own repository with the history of the folder, and its checks run there on every pull request.
- The package is on npm with its licence and the licences of the packages in its bundled file.
- This repository holds no source of the library. Both applications use the same exact version, and CI fails when they differ.
- The shared cases of that version still run through Jint here, and the comparison with Markdig still runs on them.
- Building and running both applications needs no internet access once their packages are restored ([SPEC-21](SPEC-21-offline-intranet-operation.md)), and the licences in a release stay complete ([SPEC-59](SPEC-59-licences-of-shipped-packages.md)).
- The buttons give the same text and selection as before the move, shown by the shared cases.
- Each known limit above is fixed in the library with new cases, or stays named in its documentation.

## Verification

- The checks of the new repository, the web client's `npm run check` and every .NET test project pass.
- The user tries the toolbar by hand in both applications with the published version.
