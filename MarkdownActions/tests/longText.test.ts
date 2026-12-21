import { describe, expect, it, vi } from 'vitest';
import { contentParser } from '../src/contentParser';
import { press } from '../src/index';

const hundredTimes = (lines: readonly string[]) =>
  Array.from({ length: 100 }, () => lines)
    .flat()
    .join('\n\n');

describe('italic on hundreds of lines', () => {
  it('marks every line but those that cannot be marked, and takes the marks away again', () => {
    // Marks around the words with `2*50` would pair with its asterisk.
    const text = hundredTimes([
      'Zed pays now.',
      'The **dock** opens at 9.',
      'See [the map](https://x.invalid/a).',
      'Pay 2*50 credits.',
    ]);

    const once = press('italic', { text, start: 0, end: text.length });

    expect(once.text).toBe(
      hundredTimes([
        '*Zed pays now.*',
        '*The **dock** opens at 9.*',
        '*See [the map](https://x.invalid/a).*',
        'Pay 2*50 credits.',
      ]),
    );
    expect(press('italic', once).text).toBe(text);
  });
});

describe('bold on a long list that ends in an item with no words', () => {
  const list = (item: string) => Array.from({ length: 500 }, () => item).join('\n');
  const text = `${list('- Kira Nerys, first officer')}\n-`;

  it('marks the other items', () => {
    const { text: marked } = press('bold', { text, start: 0, end: text.length });

    expect(marked).toBe(`${list('- **Kira Nerys, first officer**')}\n-`);
  });

  it('reads the text only a few times', () => {
    const parse = vi.spyOn(contentParser, 'parse');

    press('bold', { text, start: 0, end: text.length });

    expect(parse.mock.calls.length).toBeLessThan(12);
  });
});

describe('bold at a caret after bold italic words', () => {
  it('reads the whole of a long text only a few times', () => {
    const text = `${hundredTimes(['Zed pays **Vex** now.'])}\n\n***Zed*** ***pays***`;
    const parse = vi.spyOn(contentParser, 'parse');
    parse.mockClear();

    press('bold', { text, start: text.length, end: text.length });

    const long = parse.mock.calls.filter(([read]) => String(read).length >= text.length);
    expect(long.length).toBeLessThan(4);
  });

  it('reads each text only once', () => {
    const text = '***Zed*** ***pays***';
    const parse = vi.spyOn(contentParser, 'parse');
    parse.mockClear();

    press('bold', { text, start: text.length, end: text.length });

    const texts = parse.mock.calls.map(([read]) => read);
    expect(texts).toHaveLength(new Set(texts).size);
  });
});
