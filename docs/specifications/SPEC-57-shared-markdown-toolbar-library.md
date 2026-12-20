# SPEC-57: Shared Markdown toolbar library

## Purpose and scope

The formatting toolbar exists twice: `Frontend/src/content/contentEdits.ts` for the web client and `ContentBodyEdits.cs` for the Management application. Both hold the same rules, and both guess with regular expressions where the Markdown marks are. The review of [WEBFORM-34](legacy-features/webforms/WEBFORM-34-contacts.md) ([PR #105](https://github.com/LoZeno/SciFiLarpNetwork/pull/105)) kept finding texts those guesses get wrong, and every fix had to be made in both files.

This specification replaces both with one small JavaScript library of our own. It finds the marks with a Markdown parser instead of guessing. The web client runs it in the browser, and the Management application runs the same file with Jint, a JavaScript interpreter for .NET.

Requested by the user on 2026-12-20, during the review of PR #105. Players and administrators get the same buttons as before; only wrong results change.

### What was tried first

Checked on 2026-12-20:

- No library was found that offers toolbar actions in both JavaScript and .NET.
- `markdown-actions`, `@uiw/react-md-editor` and GitHub's `markdown-toolbar-element` each put one pair of marks around several paragraphs, a whole list or a picture, which our editors already handle.
- Tiptap handled the tried cases, but it replaces the text box with a rich text editor, which the Management application could only show in an embedded browser.
- Jint 4.18.2 ran today's `contentEdits.ts`, with its types removed, and the `@lezer/markdown` 1.8.3 parser in a .NET 10 console program on the development machine. The first load took about 0.4 seconds, and parsing 2,000 characters about 0.1 seconds.

## Product model

- Bold, Italic, Heading, Bulleted list and Numbered list give the same text and the same selection in both applications.
- Every button toggles: pressed again on the same selection, it takes its own marks away. Pressing the other list button, or Heading on a list, replaces the marker.
- The behaviour the two editors have when this row starts is kept, with its tests: each line or paragraph is marked by itself, and pictures, dividers and code blocks are left alone.
- Inserting a picture or a video stays in the Management application.

### Technical decisions

- The library takes a text, its selection and the button, and returns the new text and selection. It knows nothing about browsers, React or Avalonia.
- `@lezer/markdown` finds the marks. It is used only for the toolbar. The rule of WEBFORM-34 stays: the server's Markdig pipeline alone decides what is shown, and the web client never draws from its own parse.
- The two parsers can disagree on rare texts, so a test compares them on a shared set of texts.
- The library is a Node package in this repository, in a new top-level `MarkdownActions` folder with its own `package.json`, tests and README. It is not published on npm in this row.
- `Frontend/package.json` refers to that folder, and the web client's build includes the library from there.
- The library is also bundled, with its parser, into one file that is committed to the repository. The Management application ships that file as an embedded resource, so the .NET build does not need Node. Both applications work with no internet access ([SPEC-21](SPEC-21-offline-intranet-operation.md)).
- CI builds the bundled file again and fails when it differs from the committed one.
- The shared cases are one plain JSON file in the library's folder, read by the JavaScript and the .NET tests.
- Jint runs only this bundled file, never text from a user or the network as code.

### Why the library stays in this repository

Decided by the user on 2026-12-20. The toolbar rules still change often, and here a fix, its tests and both applications change in one pull request. The comparison with the server's Markdig pipeline needs that pipeline, which lives here. Publishing on npm would only help the web client, because the Management application needs the bundled file either way. Moving the library to its own repository is listed as [future work](SPEC-22-implementation-order.md#future-work).

### To settle when the row starts

- When the Management application loads the library, so that the first press of a button does not wait for it.
- Whether the Management application's supported platforms ([SPEC-07](SPEC-07-cross-platform-support.md)) all run it, including any trimming of the published application.

## Acceptance criteria

- `contentEdits.ts` and the bold, italic, heading and list code of `ContentBodyEdits.cs` are gone, and both applications use the same library.
- CI fails when the committed bundled file does not match the library's source.
- The library's folder uses nothing from `Frontend`, `Management`, `Backend` or `Shared`, so it can move to its own repository later.
- One set of cases, each a text, a selection, a button and the expected result, runs against the library in JavaScript and through Jint in .NET.
- The set holds every toolbar case of the tests of both applications when this row starts.
- Every button pressed twice gives the original text back, except that marks of the same kind inside the selected words go: Italic pressed twice on `Zed *pays*` gives `Zed pays`.
- Switching between the two lists leaves one marker on each line, with tests.
- With only a caret inside a marked phrase, Bold or Italic ends the phrase at the caret and starts it again after it, and a second press joins it again, with tests.
- Bold on a selection that covers part of an italic phrase together with words outside it, such as `pay* Vex` in `*Zed pay* Vex`, gives the right marks and shows no loose asterisks, with tests; the same for Italic across a bold phrase. Today these can come out wrong.
- The same holds when a selection starts or ends inside a word, next to punctuation.
- A test fails when the toolbar's parser and the server's Markdig pipeline disagree about the marks of the shared texts.
- Typing, undo and the caret after a button press work in both applications as before.
- Both applications work with no internet access, and the licences of the new packages are recorded as SPEC-21 asks.

## Verification

- `npm run check`, the browser stories and every .NET test project pass.
- The time of the first and of a later button press in the Management application is measured on 2,000 characters and written in the pull request.
- The user tries the toolbar by hand in both applications before the row is marked done.
