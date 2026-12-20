import { act, cleanup, fireEvent, render, screen } from '@testing-library/react';
import { useState } from 'react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ApiError } from '../../src/api/client';
import type { ContentBlock } from '../../src/content/contentBlocks';
import { ContentEditor } from '../../src/content/ContentEditor';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';

function blocksOf(text: string): readonly ContentBlock[] {
  const inline = { text: `Preview of ${text}`, isBold: false, isItalic: false, isCode: false };
  return [{ type: 'text', indent: 0, headingLevel: 0, marker: '', inlines: [inline] }];
}

/** A server whose answers the test gives one by one. */
function slowServer() {
  const answers: {
    readonly resolve: (blocks: readonly ContentBlock[]) => void;
    readonly reject: (error: unknown) => void;
  }[] = [];
  const request = vi.fn(
    (_text: string) =>
      new Promise<readonly ContentBlock[]>((resolve, reject) => {
        answers.push({ resolve, reject });
      }),
  );
  const answer = (index: number, text: string) =>
    act(async () => answers[index]?.resolve(blocksOf(text)));
  const refuse = (index: number, code: string) =>
    act(async () => answers[index]?.reject(new ApiError(400, code)));
  return { request, answer, refuse, asked: () => request.mock.calls.map(([text]) => text) };
}

function Editor({
  initial,
  request,
}: {
  readonly initial: string;
  readonly request: (text: string) => Promise<readonly ContentBlock[]>;
}) {
  const [text, setText] = useState(initial);
  return (
    <ContentEditor
      label="Notes"
      text={text}
      disabled={false}
      onChange={setText}
      requestPreview={request}
    />
  );
}

function open(initial = '', request = slowServer().request) {
  return render(
    <LocaleProvider initialLocale="en">
      <Editor initial={initial} request={request} />
    </LocaleProvider>,
  );
}

function notes(): HTMLTextAreaElement {
  return screen.getByRole('textbox', { name: 'Notes' });
}

function type(text: string) {
  fireEvent.change(notes(), { target: { value: text } });
}

function wait(milliseconds: number) {
  return act(async () => vi.advanceTimersByTimeAsync(milliseconds));
}

describe('ContentEditor preview (WEBFORM-34)', () => {
  beforeEach(() => {
    vi.useFakeTimers();
  });

  afterEach(() => {
    cleanup();
    vi.useRealTimers();
  });

  it('asks for nothing while the player is typing', async () => {
    const server = slowServer();
    open('', server.request);
    for (const text of ['V', 'Ve', 'Vex']) {
      type(text);
      await wait(399);
    }

    expect(server.asked()).toEqual([]);
  });

  it('asks 400 ms after typing stops', async () => {
    const server = slowServer();
    open('', server.request);
    type('Ve');
    await wait(100);
    type('Vex');
    await wait(400);

    expect(server.asked()).toEqual(['Vex']);
  });

  it('shows the answer', async () => {
    const server = slowServer();
    open('Vex', server.request);
    await wait(400);
    await server.answer(0, 'Vex');

    expect(screen.getByText('Preview of Vex')).toBeDefined();
  });

  it('keeps one request in flight', async () => {
    const server = slowServer();
    open('one', server.request);
    await wait(400);
    type('two');
    await wait(400);
    type('three');
    await wait(400);

    expect(server.asked()).toEqual(['one']);
  });

  it('then asks only for the latest text', async () => {
    const server = slowServer();
    open('one', server.request);
    await wait(400);
    type('two');
    await wait(400);
    type('three');
    await wait(400);
    await server.answer(0, 'one');

    expect(server.asked()).toEqual(['one', 'three']);
  });

  it('sends no waiting request when an answer arrives while the player types again', async () => {
    const server = slowServer();
    open('one', server.request);
    await wait(400);
    type('two');
    await wait(400);
    type('three');
    await server.answer(0, 'one');

    expect(server.asked()).toEqual(['one']);
  });

  it('drops an answer for a text that has changed', async () => {
    const server = slowServer();
    open('one', server.request);
    await wait(400);
    type('two');
    await server.answer(0, 'one');

    expect(screen.queryByText('Preview of one')).toBeNull();
  });

  it('keeps the newer preview when a late answer arrives', async () => {
    const server = slowServer();
    open('one', server.request);
    await wait(400);
    await server.answer(0, 'one');
    type('two');
    await wait(400);
    type('one');
    type('three');
    await server.answer(1, 'two');
    await wait(400);
    await server.answer(2, 'three');

    expect(screen.getByText('Preview of three')).toBeDefined();
  });

  it('asks for nothing when the text is empty', async () => {
    const server = slowServer();
    open('one', server.request);
    type('  ');
    await wait(1000);

    expect(server.asked()).toEqual([]);
  });

  it('clears the preview of an emptied text at once', async () => {
    const server = slowServer();
    open('one', server.request);
    await wait(400);
    await server.answer(0, 'one');
    type('');

    expect(screen.queryByText('Preview of one')).toBeNull();
  });

  it('says why a text cannot be shown', async () => {
    const server = slowServer();
    open('one', server.request);
    await wait(400);
    await server.refuse(0, 'errors.playerMediaNotAllowed');

    expect(screen.getByText("Pictures and videos can't be added here.")).toBeDefined();
  });

  it('asks for nothing after it is closed', async () => {
    const server = slowServer();
    const { unmount } = open('one', server.request);
    unmount();
    await wait(1000);

    expect(server.asked()).toEqual([]);
  });
});

describe('ContentEditor toolbar', () => {
  afterEach(cleanup);

  it.each([
    ['Bold', 'Owes **me** 200'],
    ['Italic', 'Owes *me* 200'],
    ['Heading', '## Owes me 200'],
    ['Bulleted list', '- Owes me 200'],
    ['Numbered list', '1. Owes me 200'],
  ])('%s changes the selected text', (name, expected) => {
    open('Owes me 200');
    notes().setSelectionRange(5, 7);
    fireEvent.click(screen.getByRole('button', { name }));

    expect(notes().value).toBe(expected);
  });

  it.each([
    ['a word with the space after it', 'Owes me 200', 5, 8, 'Owes **me** 200', 'me'],
    ['a word with the space before it', 'Owes me 200', 4, 7, 'Owes **me** 200', 'me'],
    ['two paragraphs', 'one\n\ntwo', 0, 8, '**one**\n\n**two**', 'one**\n\n**two'],
    ['list items', '- one\n2. two', 0, 12, '- **one**\n2. **two**', 'one**\n2. **two'],
    ['text after a dash', '200 - 5', 4, 7, '200 **- 5**', '- 5'],
    ['only a space', 'a b', 1, 2, 'a ****b', ''],
    [
      'the text around a picture',
      'one\n\n![Dock](media:1)\n\ntwo',
      0,
      26,
      '**one**\n\n![Dock](media:1)\n\n**two**',
      'one**\n\n![Dock](media:1)\n\n**two',
    ],
    [
      'the text around a divider',
      'one\n\n---\n\ntwo',
      0,
      13,
      '**one**\n\n---\n\n**two**',
      'one**\n\n---\n\n**two',
    ],
    [
      'the text around a code block',
      'one\n```\na - b\n```\ntwo',
      0,
      21,
      '**one**\n```\na - b\n```\n**two**',
      'one**\n```\na - b\n```\n**two',
    ],
    ['nothing of a picture', '![Dock](media:1)', 0, 16, '![Dock](media:1)', '![Dock](media:1)'],
  ])('Bold marks %s', (_case, text, start, end, expected, selected) => {
    open(text);
    notes().setSelectionRange(start, end);
    fireEvent.click(screen.getByRole('button', { name: 'Bold' }));
    const { value, selectionStart, selectionEnd } = notes();

    expect([value, value.slice(selectionStart, selectionEnd)]).toEqual([expected, selected]);
  });

  it.each([
    ['an empty text', '', 0, 2],
    ['the end of a line', 'Owes me\nPays', 12, 14],
    ['the middle of a line', 'Pays', 2, 4],
  ])('keeps the caret in its place when a list starts at %s', (_case, text, caret, expected) => {
    open(text);
    notes().setSelectionRange(caret, caret);
    fireEvent.click(screen.getByRole('button', { name: 'Bulleted list' }));

    expect([notes().selectionStart, notes().selectionEnd]).toEqual([expected, expected]);
  });

  it('keeps the selected lines selected when they become a list', () => {
    open('one\ntwo');
    notes().setSelectionRange(1, 5);
    fireEvent.click(screen.getByRole('button', { name: 'Bulleted list' }));

    expect([notes().selectionStart, notes().selectionEnd]).toEqual([0, 11]);
  });

  it('puts the caret between the markers when nothing is selected', () => {
    open('');
    fireEvent.click(screen.getByRole('button', { name: 'Bold' }));

    expect([notes().selectionStart, notes().selectionEnd]).toEqual([2, 2]);
  });

  it('returns the keyboard to the text', () => {
    open('Vex');
    fireEvent.click(screen.getByRole('button', { name: 'Bold' }));

    expect(document.activeElement).toBe(notes());
  });

  it.each([
    ['Italic', 'Owes me 200', 5, 7],
    ['Bold', 'Owes me 200', 5, 7],
    ['Italic', 'Owes **me** 200', 7, 9],
    ['Bold', '- one\n\n- two', 0, 12],
    ['Bold', '', 0, 0],
    ['Italic', 'Vex (**owes**) me', 0, 17],
    ['Italic', '2*50 credits', 0, 12],
    ['Bold', '2*50 credits', 0, 12],
    ['Bold', '**Owes me 200**', 7, 9],
    ['Bold', '**Owes me 200**', 2, 6],
    ['Bold', '**Owes me 200**', 7, 7],
    ['Bold', '**Owes me 200**', 4, 4],
    ['Bold', '**Owes** me', 8, 8],
    ['Heading', 'Debts', 0, 5],
    ['Bulleted list', 'one\n\ntwo', 0, 8],
    ['Bulleted list', '  one', 2, 2],
    ['Numbered list', 'one\ntwo', 0, 7],
    ['Numbered list', '', 0, 0],
  ])('%s pressed twice restores %j', (name, text, start, end) => {
    open(text);
    notes().setSelectionRange(start, end);
    fireEvent.click(screen.getByRole('button', { name }));
    fireEvent.click(screen.getByRole('button', { name }));

    expect(notes().value).toBe(text);
  });

  it.each([
    ['Bold', '**me**', 0, 6, 'me'],
    ['Italic', '**me**', 2, 4, '***me***'],
    ['Italic', '***me***', 3, 5, '**me**'],
    ['Bold', '***me***', 0, 8, '*me*'],
    ['Bold', '**a *b* c**', 0, 11, 'a *b* c'],
    ['Bold', '**one**\ntwo', 0, 11, '**one**\n**two**'],
    ['Bold', '**one** and **two**', 0, 19, '**one and two**'],
    ['Bold', 'Vex **owes** me **200**', 6, 21, 'Vex **owes me 200**'],
    ['Italic', '*one* and *two*', 1, 14, '*one and two*'],
    ['Bold', '**Owes me 200**', 7, 9, '**Owes** me **200**'],
    ['Bold', '**Owes me 200**', 2, 6, 'Owes **me 200**'],
    ['Bold', '**Owes me 200**', 10, 13, '**Owes me** 200'],
    ['Italic', '***Owes me 200***', 8, 10, '***Owes* me *200***'],
    ['Italic', '**Owes me 200**', 7, 9, '**Owes *me* 200**'],
    ['Italic', '2 * 3 and 4 * 5', 4, 11, '2 * *3 and 4* * 5'],
    ['Bold', '**one**two**three**', 0, 19, '**onetwothree**'],
    ['Bold', '**Meet Zed. Pay 200**', 7, 10, '**Meet** Zed. **Pay 200**'],
    ['Bold', '**Vex (owes) me**', 7, 11, '**Vex** (owes) **me**'],
    ['Bold', '**Dock 4!**', 7, 8, '**Dock** 4!'],
    ['Bold', '**Zed ![a](media:1) me**', 2, 5, 'Zed **![a](media:1) me**'],
    ['Bold', '**Owes** me', 9, 11, '**Owes me**'],
    ['Bold', '**Vex *owes* me**', 7, 11, '**Vex** *owes* **me**'],
    ['Italic', '*Vex **owes me** 200*', 7, 11, '*Vex* **owes *me*** *200*'],
    ['Italic', 'Zed *pays* Vex', 0, 10, '*Zed pays* Vex'],
    ['Bold', 'Vex (**owes**) me', 0, 17, '**Vex (owes) me**'],
    ['Italic', '*Zed pay* Vex', 5, 13, '*Zed pay Vex*'],
    ['Bold', '**Owes** **me**', 0, 15, 'Owes me'],
    ['Bold', '***dock. pay* now** 200', 3, 17, '*dock. pay* now 200'],
  ])('%s changes only its own emphasis in %j', (name, text, start, end, expected) => {
    open(text);
    notes().setSelectionRange(start, end);
    fireEvent.click(screen.getByRole('button', { name }));

    expect(notes().value).toBe(expected);
  });

  it.each([
    ['Italic', 'call *Zed*', 0, 10, 'call Zed'],
    ['Bold', '**one** and **two**', 0, 19, 'one and two'],
  ])('%s pressed twice leaves no marks in %j', (name, text, start, end, expected) => {
    open(text);
    notes().setSelectionRange(start, end);
    fireEvent.click(screen.getByRole('button', { name }));
    fireEvent.click(screen.getByRole('button', { name }));

    expect(notes().value).toBe(expected);
  });

  it.each([
    ['Numbered list', '- one\n- two', '1. one\n2. two'],
    ['Bulleted list', '1. one\n2) two', '- one\n- two'],
    ['Bulleted list', '* one\n+ two', 'one\ntwo'],
    ['Bulleted list', '- one\ntwo', '- one\n- two'],
    ['Bulleted list', '- ## one\ntwo', '- ## one\n- two'],
    ['Numbered list', '- one\n  - two', '1. one\n  2. two'],
    ['Heading', '# Debts', '## Debts'],
    ['Heading', '- Debts', '## Debts'],
    ['Heading', '- ## Debts', '## Debts'],
    ['Bulleted list', '## Debts', '- Debts'],
    ['Numbered list', '- 12. Meet Zed\n- 14. Pay Vex', '1. 12. Meet Zed\n2. 14. Pay Vex'],
    ['Bulleted list', '1. 12. Meet Zed\n2. 14. Pay Vex', '- 12. Meet Zed\n- 14. Pay Vex'],
    ['Heading', '- 12. Meet Zed', '## 12. Meet Zed'],
    ['Bulleted list', 'one\n- - -\ntwo', '- one\n- - -\n- two'],
    ['Bulleted list', 'one\n```\n# a\n```\ntwo', '- one\n```\n# a\n```\n- two'],
    ['Heading', '> Ask Zed', '> ## Ask Zed'],
    ['Heading', '> > Ask Zed', '> > ## Ask Zed'],
    ['Bulleted list', '> Ask Zed', '> - Ask Zed'],
    ['Numbered list', '> ## Ask Zed', '> 1. Ask Zed'],
    ['Heading', '> ## Ask Zed', '> Ask Zed'],
  ])('%s leaves one marker on each line of %j', (name, text, expected) => {
    open(text);
    notes().setSelectionRange(0, text.length);
    fireEvent.click(screen.getByRole('button', { name }));

    expect(notes().value).toBe(expected);
  });

  it.each([
    ['Bulleted list', '- Pays', 4, 2],
    ['Bulleted list', '- Pays', 1, 0],
    ['Numbered list', '- Pays', 4, 5],
  ])('%s keeps the caret in its place in %j at %i', (name, text, caret, expected) => {
    open(text);
    notes().setSelectionRange(caret, caret);
    fireEvent.click(screen.getByRole('button', { name }));

    expect([notes().selectionStart, notes().selectionEnd]).toEqual([expected, expected]);
  });

  it.each([
    ['Bold', 'Owes **me**', 9, 'Owes **me**|'],
    ['Italic', '*me*', 3, '*me*|'],
    ['Bold', 'Owes **me **', 10, 'Owes **me** |'],
    ['Italic', '***me***', 5, '***me*|**'],
    ['Bold', '***me***', 6, '***me***|'],
    ['Italic', '* one *me*', 9, '* one *me*|'],
    ['Italic', '**me**', 4, '**me*|***'],
    ['Bold', 'Owes**me**', 4, 'Owes**|me**'],
    ['Bold', '**Owes me**', 7, '**Owes** |**me**'],
    ['Bold', '**Owes**', 2, '|**Owes**'],
    ['Bold', '**Owes** ', 9, '**Owes |**'],
  ])('%s pressed in %j at %i gives %j', (name, text, caret, expected) => {
    open(text);
    notes().setSelectionRange(caret, caret);
    fireEvent.click(screen.getByRole('button', { name }));
    const { value, selectionStart } = notes();

    expect(`${value.slice(0, selectionStart)}|${value.slice(selectionStart)}`).toBe(expected);
  });

  it('leaves the caret alone when typing goes on after a button that changed nothing', () => {
    open('![Dock](media:1)');
    notes().setSelectionRange(0, 16);
    fireEvent.click(screen.getByRole('button', { name: 'Bold' }));
    type('Vex');

    expect(notes().selectionStart).toBe(3);
  });

  it.each([
    ['the line after the selection', 'one\ntwo\nthree', 4, '1. one\ntwo\nthree'],
    ['a blank line', 'one\n\ntwo', 8, '1. one\n\n2. two'],
  ])('does not number %s', (_case, text, end, expected) => {
    open(text);
    notes().setSelectionRange(0, end);
    fireEvent.click(screen.getByRole('button', { name: 'Numbered list' }));

    expect(notes().value).toBe(expected);
  });

  it('numbers every selected line', () => {
    open('one\ntwo\nthree');
    notes().setSelectionRange(1, 5);
    fireEvent.click(screen.getByRole('button', { name: 'Numbered list' }));

    expect(notes().value).toBe('1. one\n2. two\nthree');
  });
});

describe('ContentEditor tabs', () => {
  afterEach(cleanup);

  it('starts on Write', () => {
    open();

    expect(screen.getByRole('tab', { selected: true }).textContent).toBe('Write');
  });

  it('puts the text behind the preview on phones', () => {
    open();
    fireEvent.click(screen.getByRole('tab', { name: 'Preview' }));

    expect(notes().closest('.content-pane-behind')).not.toBeNull();
  });
});
