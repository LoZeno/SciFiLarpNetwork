import { describe, expect, it } from 'vitest';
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
