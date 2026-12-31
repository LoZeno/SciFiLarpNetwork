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

  it('changes the selected text of a story written with Windows line breaks', () => {
    open('Dock news\r\n\r\nPier nine is closed.');
    notes().setSelectionRange(16, 20);
    fireEvent.click(screen.getByRole('button', { name: 'Bold' }));

    expect(notes().value).toBe('Dock news\n\nPier **nine** is closed.');
  });

  it('keeps Windows line breaks when a button changes nothing', () => {
    const onChange = vi.fn();
    render(
      <LocaleProvider initialLocale="en">
        <ContentEditor
          label="Notes"
          text={'![Dock](media:1)\r\nClosed'}
          disabled={false}
          onChange={onChange}
          requestPreview={slowServer().request}
        />
      </LocaleProvider>,
    );
    notes().setSelectionRange(0, 16);
    fireEvent.click(screen.getByRole('button', { name: 'Bold' }));

    expect(onChange).not.toHaveBeenCalled();
  });

  it('selects what the toolbar library selects', () => {
    open('one\ntwo');
    notes().setSelectionRange(1, 5);
    fireEvent.click(screen.getByRole('button', { name: 'Bulleted list' }));

    expect([notes().selectionStart, notes().selectionEnd]).toEqual([0, 11]);
  });

  it('puts the caret where the toolbar library puts it', () => {
    open('');
    fireEvent.click(screen.getByRole('button', { name: 'Bold' }));

    expect([notes().selectionStart, notes().selectionEnd]).toEqual([2, 2]);
  });

  it('returns the keyboard to the text', () => {
    open('Vex');
    fireEvent.click(screen.getByRole('button', { name: 'Bold' }));

    expect(document.activeElement).toBe(notes());
  });

  it('leaves the caret alone when typing goes on after a button that changed nothing', () => {
    open('![Dock](media:1)');
    notes().setSelectionRange(0, 16);
    fireEvent.click(screen.getByRole('button', { name: 'Bold' }));
    type('Vex');

    expect(notes().selectionStart).toBe(3);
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
