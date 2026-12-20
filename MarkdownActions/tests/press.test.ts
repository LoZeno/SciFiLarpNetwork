import { describe, expect, it } from 'vitest';
import { buttons, press, readEmphasis, type Button } from '../src/index';

describe('press', () => {
  it('keeps a selection past the end inside the text', () => {
    expect(press('bold', { text: 'Vex', start: 0, end: 99 })).toEqual({
      text: '**Vex**',
      start: 2,
      end: 5,
    });
  });

  it('keeps a selection before the start inside the text', () => {
    expect(press('italic', { text: 'Vex', start: -4, end: 3 }).text).toBe('*Vex*');
  });

  it('refuses a button it does not know', () => {
    expect(() => press('underline' as Button, { text: 'Vex', start: 0, end: 3 })).toThrow(
      RangeError,
    );
  });

  it('lists the five toolbar buttons', () => {
    expect(buttons).toEqual(['bold', 'italic', 'heading', 'bulletedList', 'numberedList']);
  });
});

describe('readEmphasis', () => {
  it('reads each phrase, outer ones first, with the letters a reader sees in it', () => {
    expect(readEmphasis('***me*** and *[Zed](https://x.invalid)* `**no**`')).toEqual([
      { bold: false, letters: 'me' },
      { bold: true, letters: 'me' },
      { bold: false, letters: 'Zed' },
    ]);
  });
});
