# SPEC-60: Markdown toolbar refinements

## Requirement

Settle the review notes on the Markdown toolbar library ([SPEC-57](SPEC-57-shared-markdown-toolbar-library.md)) that were left open so that the rest of the work could go on.

Decided by the user on 2026-12-21, during the review of [PR #106](https://github.com/LoZeno/SciFiLarpNetwork/pull/106): that pull request fixes what must be fixed and what it made worse than before, and every other note comes here.

## Open notes

### Lines that a list item held, when it loses its marker

Taking away the marker of an item, or making the item a heading, leaves the lines it held without an item. Those that start with four or more spaces are then read as code, although the writer pressed a button on another line:

| Text, with the caret in `a` | Button | Result today |
| --- | --- | --- |
| `- a`, then `    - b` | Heading | `## a`, and `    - b` is shown as code |
| `- a`, a blank line, then `    more` | Bulleted list | `a`, and `    more` is shown as code |

The toolbar did the same before SPEC-57. The reviewer suggests giving such lines at most three spaces, as the library already does for the selected lines that lose their marker, and leaving out lines that were code before the press.

To decide: whether a second press must then give back the original spaces, which a line with fewer spaces no longer tells.

## Acceptance criteria

- Each open note is fixed, with shared cases for one and for two presses, or is named as a limit in SPEC-57.
- The library's own rules stay: its tests hold the cases, both applications use the same bundled file, and no rule is written again in an application.

## Verification

- The library's `npm run check`, the web client's `npm run check` and the Management tests pass.
