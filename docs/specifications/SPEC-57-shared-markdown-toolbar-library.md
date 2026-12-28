# SPEC-57: Shared Markdown toolbar library

## Purpose and scope

Before this specification the formatting toolbar existed twice: `Frontend/src/content/contentEdits.ts` for the web client and `ContentBodyEdits.cs` for the Management application. Both held the same rules, and both guessed with regular expressions where the Markdown marks were. The review of [WEBFORM-34](legacy-features/webforms/WEBFORM-34-contacts.md) ([PR #105](https://github.com/LoZeno/SciFiLarpNetwork/pull/105)) kept finding texts those guesses got wrong, and every fix had to be made in both files.

This specification replaced both with one small JavaScript library of our own, in `MarkdownActions`. It finds the marks with a Markdown parser instead of guessing; [What the parser finds](#what-the-parser-finds) lists what still uses regular expressions. The web client runs it in the browser, and the Management application runs the same file with Jint, a JavaScript interpreter for .NET.

Requested by the user on 2026-12-20, during the review of PR #105. Players and administrators get the same buttons as before; only wrong results change.

Since [SPEC-60](SPEC-60-markdown-toolbar-library-repository.md) the library is the [markdown-toolbar-actions](https://github.com/LoZeno/markdown-toolbar-actions) npm package, in its own repository, whose README holds its rules and known limits. This specification stays as the record of why the library exists; where it names the `MarkdownActions` folder, read that repository.

### What was tried first

Checked on 2026-12-20:

- No library was found that offers toolbar actions in both JavaScript and .NET.
- `markdown-actions`, `@uiw/react-md-editor` and GitHub's `markdown-toolbar-element` each put one pair of marks around several paragraphs, a whole list or a picture, which our editors already handle.
- Tiptap handled the tried cases, but it replaces the text box with a rich text editor, which the Management application could only show in an embedded browser.
- Jint 4.18.2 ran today's `contentEdits.ts`, with its types removed, and the `@lezer/markdown` 1.8.3 parser in a .NET 10 console program on the development machine. The first load took about 0.4 seconds, and parsing 2,000 characters about 0.1 seconds.

## Product model

- Bold, Italic, Heading, Bulleted list and Numbered list give the same text and the same selection in both applications.
- Every button toggles: pressed again on the same selection, it takes its own marks away. Pressing the other list button, or Heading on a list, replaces the marker. A list marker goes after the spaces before a line, so a nested item stays nested, and each nested list has its own numbers. When a marker becomes wider or narrower, as from `- ` to `1. `, the lines that its item holds move with it, also those that are not selected. A Heading marker goes before spaces that would make its line code.
- The behaviour the two editors have when this row starts is kept, with its tests: each line or paragraph is marked by itself, and pictures alone on their line, dividers and code blocks are left alone.
- When no asterisks can show what a press asks for, the text stays as it is: Italic on `2*50 credits`, or Bold on part of a link's address. With several lines selected, only the lines where that happens stay as they are.
- An asterisk that is text at an end of the selection stays outside the new marks, with the punctuation outside it: Bold on `200 credits*.` gives `**200 credits***.`. One limit is known: Bold or Italic can do nothing when the selection starts or ends inside a word, or beside an emoji, and an asterisk that is text stands close by, as with only `edits*,` selected in `credits*,`. Of 30,000 generated selections in texts with such asterisks, the library showed the style asked for at 27,894 and the toolbar before SPEC-57 at 23,982. That toolbar did better at 293; at 119 of those the library did nothing. Bold or Italic on one of two styled words with nothing between them, as in `*Kira**Go*`, can do nothing.
- Marks go around a link or a phrase with underscores, or inside it, never across one of its ends. Bold from a word before a link into the link's text marks the word and the part of the text apart.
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
- The Management application presses a button away from the window's thread, because on a text of 20,000 characters a press takes up to about a second in Jint, and on one of 2,000 up to about a third of a second. A press at a caret works in its paragraph alone when Markdown reads the same there as in the whole text, since it reads the text many times. The result is used only if the text and its selection have not changed while it ran. A press made while another runs waits for it and works on its result, and saving waits for the presses made before it.
- Jint stops a press that is about to fill its thread's stack, or that takes ten seconds. A text with about a thousand asterisks together or more, or hundreds of styles inside each other, can then show the editor's error message and stay as it was, where a full stack would close the application.

### What the parser finds

`@lezer/markdown` finds:

- the bold and italic phrases written with asterisks, and the asterisks that open and close each;
- code blocks, dividers and the underlines of headings, whose lines the toolbar leaves alone;
- the closing `##` of a heading such as `## Title ##`, which stays outside the asterisks;
- pictures, which a line can hold alone and then gets no emphasis; beside words a picture is marked whole;
- inline code, characters after a backslash and entities such as `&amp;`, which the toolbar never splits;
- everything else, such as links and phrases with underscores.

The server shows HTML tags as text, so the library turns HTML off in its parser too, and Bold and Italic work beside a tag. Web and mail addresses in angle brackets stay links. The parser has no setting for a tag that starts a line under other text, so the library takes that rule out of the parser's own list. The shared cases about tags fail if a parser update changes that list.

A line such as `[Kira]: Yes.` is text on the server unless a picture or a `[text][Kira]` link uses its label. The library reads it the same way, so Bold and Italic work on it, and they leave alone a line whose address is used. Brackets without an address, as in `[OOC: late]`, are text too, although the library's parser takes them for a link.

For Bold and Italic the library works out which words each phrase should hold and writes the asterisks from that. It then reads the new text with the parser again. If the parser does not find exactly those phrases, or anything else in the text changed, the press leaves the text, or the lines where that happens, as it was.

With only a caret, empty asterisks count as marks only once something is typed between them. So the library puts a letter or a space at the caret, reads and checks the text with it, and takes it out again. When typing there would move a style from one word to another, nobody can tell which reading is meant, and the text stays as it is. One limit is known: beside asterisks that are text, as in `2*3` or `\*x\*`, a second press at a caret can pair an empty mark with one of those. Of 3,000 generated carets, each pressed once and twice in texts with such words, that went wrong at 11. The marks can also stay after a second press right between styled words that touch each other, as in `***Vex****Vex*`, or right after a backslash. A second press that joins the phrases again looks for the text from which the same press makes the present one.

Markdown reads no marks before a space. When a writer starts a style right after a word and then types a space, the next press of Bold or Italic moves the marks past that space. Without a next press they stay where they are and show as asterisks. The same can happen around a single emoji or symbol, such as `🚀` or `€`, that stands between two bold or italic words.

List markers need spaces that Markdown reads, so a press changes the spaces of a line that would otherwise become code or words of the line above: after both list markers of `- a`, a blank line and `    - b` are taken away, `b` keeps three spaces, and a second press nests it again with three. A third level in such a list comes back on the second. A line that only the marker of a selected item keeps from being code gets no marker of its own from the list buttons, so code between two lines comes back as it was. When an item loses its marker, also to Heading, the lines it held that are not selected keep their spaces, so with four or more they are read as code: Heading on `a` of `- a` and `    - b` shows `    - b` as code. The toolbar did the same before this row. The same goes for a line with four spaces that Markdown reads as words of the line above, such as the third level of a numbered list nested by only two spaces: Heading there makes the next such line code, where the toolbar only added a visible `##` before; [SPEC-60](SPEC-60-markdown-toolbar-library-repository.md) takes it up. When one item in the middle of a numbered list becomes a bullet, Markdown reads the `3.` of the next line as words of that bullet, unless a blank line stands between them. One more limit is known. In a list nested with tabs that has blank lines, two presses of a list button bring the nested items back at the top level, as before SPEC-57: the library counts a tab as one space when it keeps such an item from becoming code.

Regular expressions still read what the parser gives no node for: the heading, list and quote markers at the start of a line, and the asterisks and spaces right beside a caret. Replacing them is not planned. A case where they disagree with the parser is a bug of the library, fixed there with a new case.

### Why the library first stayed in this repository

Decided by the user on 2026-12-20. The toolbar rules still change often, and here a fix, its tests and both applications change in one pull request. The comparison with the server's Markdig pipeline needs that pipeline, which lives here. Publishing on npm would only help the web client, because the Management application needs the bundled file either way. On 2026-12-22 the user brought the move forward, because another project wants the library: [SPEC-60](SPEC-60-markdown-toolbar-library-repository.md).

### Settled when the row started

Decided by the user on 2026-12-20:

- The library is written in TypeScript ([SPEC-14](SPEC-14-idiomatic-typescript.md)) and bundled to one JavaScript file. Its tests run with Vitest and have their own 80% coverage gate ([SPEC-10](SPEC-10-code-coverage.md)) and their own CI job.
- The Management application starts loading the library in the background when it starts, so that the first press of a button does not wait for it.
- Jint is managed .NET code and the published application is not trimmed, so every supported platform ([SPEC-07](SPEC-07-cross-platform-support.md)) runs it. CI runs the .NET tests on `linux-x64` and the row is tried on `win-arm64`; the other platforms stay in the pre-release smoke test.
- The work goes in three steps. First the library takes today's code as it is, both applications use it, and their existing tests still pass; where the two old copies disagree, the library is fixed until both test sets pass, and the pull request lists each difference. Then the toolbar tests move to the library. Then the regular expressions are replaced by the parser, with the new cases of this specification.

### Packages and licences

Checked under [SPEC-21](SPEC-21-offline-intranet-operation.md) on 2026-12-20; Jint and Acornima again on 2026-12-28, for their current versions:

| Package | Version | Licence | Where it runs | Offline |
| --- | --- | --- | --- | --- |
| `@lezer/markdown` | 1.8.3 | MIT | Library, bundled into both applications | Plain JavaScript, no network use. |
| `@lezer/common`, `@lezer/highlight` | 1.5.7, 1.2.5 | MIT | Dependencies of `@lezer/markdown`, bundled with it | Plain JavaScript, no network use. |
| Jint | 4.19.0 | BSD-2-Clause | Management application | Managed .NET code, no network use, no activation. |
| Acornima | 1.9.3 | BSD-3-Clause | Management application; the JavaScript parser Jint depends on | Managed .NET code, no network use, no activation. |
| esbuild | 0.28.2 | MIT | Builds the bundle; not shipped | Build time only. |

The bundled file ends with the licence of every package it includes, which their MIT terms ask to ship with the code. The licences of Jint and Acornima ask the same of a release of the Management application: like the notices of its other packages, theirs must be added to the release files, which this row does not do; [SPEC-59](SPEC-59-licences-of-shipped-packages.md) does it for every package.

### Where the tests live

Decided by the user on 2026-12-20: the toolbar's rules are tested once, in the library, not again in each application.

- The library's tests hold every toolbar case: a text, a selection, a button and the expected result.
- The cases are the shared JSON file. The Management tests run that file through Jint with one test, which proves the bundled file and its .NET host; no case is written again in C#.
- The comparison with the server's Markdig pipeline needs Markdig, which the library may not use, so it is a .NET test that reads the same JSON file. It lives in the Management tests, which already use the content Markdown project and Jint. It compares the bold and italic phrases each parser reads, with the letters in each, over every text of the cases, before and after the press. The library exports `readEmphasis` for it. The two parsers do disagree on some texts outside emphasis, such as `- one` followed by `2. two`, which Markdig reads as one paragraph and `@lezer/markdown` as two lists; that does not change any mark.
- Each application keeps only the tests of its own wiring: a press changes the text box, the selection and caret land where the library says, the keyboard goes back to the text, and typing and undo go on.

## Acceptance criteria

- `contentEdits.ts` and the bold, italic, heading and list code of `ContentBodyEdits.cs` are gone, and both applications use the same library.
- CI fails when the committed bundled file does not match the library's source.
- The library's folder uses nothing from `Frontend`, `Management`, `Backend` or `Shared`, so it can move to its own repository later.
- One set of cases, each a text, a selection, a button and the expected result, runs against the library in JavaScript and through Jint in .NET.
- The set holds every toolbar case of the tests of both applications when this row starts.
- Every button pressed twice gives the original text back, except that marks of the same kind inside the selected words go: Italic pressed twice on `Zed *pays*` gives `Zed pays`, and that a list line can come back with fewer spaces before it, as [What the parser finds](#what-the-parser-finds) says.
- Switching between the two lists leaves one marker on each line, with tests.
- With only a caret inside a marked phrase, Bold or Italic ends the phrase at the caret and starts it again after it, and a second press joins it again, with tests.
- Bold on a selection that covers part of an italic phrase together with words outside it, such as `pay* Vex` in `*Zed pay* Vex`, gives the right marks and shows no loose asterisks, with tests; the same for Italic across a bold phrase. Before this row these could come out wrong.
- The same holds when a selection starts or ends inside a word, next to punctuation.
- A test fails when the toolbar's parser and the server's Markdig pipeline disagree about the marks of the shared texts.
- Typing, undo and the caret after a button press work in both applications as before.
- Both applications work with no internet access, and the licences of the new packages are recorded as SPEC-21 asks.

## Verification

- `npm run check`, the browser stories and every .NET test project pass.
- The time of the first and of a later button press in the Management application is measured on 2,000 characters and written in the pull request.
- The user tries the toolbar by hand in both applications before the row is marked done.
