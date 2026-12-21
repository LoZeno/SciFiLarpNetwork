# Markdown actions

The actions of a Markdown formatting toolbar: Bold, Italic, Heading, Bulleted list and Numbered list. Give it a text, its
selection and a button; it gives back the new text and the selection to show. It knows nothing about browsers, React or
any other user interface.

The web client of SciFiLarpNetwork uses it as a package, and the Management application runs the bundled file with
[Jint](https://github.com/sebastienros/jint) ([SPEC-57](../docs/specifications/SPEC-57-shared-markdown-toolbar-library.md)).
The folder uses nothing else from this repository, so it can move to its own repository later.

## Use

```ts
import { press } from '@scifilarpnetwork/markdown-actions';

press('bold', { text: 'Owes me 200', start: 5, end: 7 });
// { text: 'Owes **me** 200', start: 7, end: 9 }
```

`buttons` lists the button names: `bold`, `italic`, `heading`, `bulletedList` and `numberedList`. A selection may be
given backwards or past the end of the text.

Every button toggles: pressed again on the selection it returns, it takes its own marks away. Each line or paragraph is
marked by itself, and pictures alone on their line, dividers and code blocks are left alone. The marks already in the
text are found with the [`@lezer/markdown`](https://github.com/lezer-parser/markdown) parser, so new marks nest inside
or around them instead of crossing them. When no asterisks can show what a press asks for, as with Italic on
`2*50 credits`, the text stays as it is; with several lines selected, only those lines do. With only a caret the marks
are checked with something typed there. Beside asterisks that are text, as in `2*3`, a second press at a caret can still
pair an empty mark with one of them.

`readEmphasis(text)` lists the bold and italic phrases the parser reads, with the letters in each. A host can compare it
with what its own Markdown renderer shows.

### Bundled file

`bundle/markdown-actions.js` is the library in one script with no imports. It defines the global `MarkdownActions`, with
the same `press`, `buttons` and `readEmphasis`. It ends with the licences of the packages it includes. It is committed so that hosts without Node, such as a .NET application, can embed it.

## Develop

```sh
npm ci
npm run check     # format, lint, types, tests with the 80% coverage gate, and the bundle check
npm run bundle    # rebuild bundle/markdown-actions.js after changing src
```

CI fails when the committed bundle does not match `src`. The bundle includes the parser packages, so a dependency update, Dependabot's included, also needs `npm run bundle` and the rebuilt file committed with it.

## Tests

`tests/cases.json` holds every toolbar case: a text, a selection, a button, how many presses, and the expected text and
selection. Cases marked `wellFormed` are also read back with the parser: the selected letters must gain the button's style
and no other letter may change. Hosts can run the same file against the bundle.

`tests/generated.test.ts` presses Bold and Italic on thousands of generated texts and checks the same of each. The texts
are the same in every run. `tests/longText.test.ts` presses Italic on hundreds of lines, some of which cannot be marked.
