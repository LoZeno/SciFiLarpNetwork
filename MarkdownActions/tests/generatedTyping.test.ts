import { expect, it } from 'vitest';
import { lettersIn } from '../src/emphasisReading';
import { press, type TextSelection } from '../src/index';

const styles = ['bold', 'italic'] as const;
type Style = (typeof styles)[number];

interface TypedWord {
  readonly word: string;
  /** The buttons pressed right before the word, after the space. */
  readonly presses: readonly Style[];
}

/** Numbers from 0 up to 1 that are the same in every run, so that a failure can be repeated. */
function repeatableNumbers(seed: number): () => number {
  let state = seed;
  return () => {
    state = (Math.imul(state, 1_664_525) + 1_013_904_223) >>> 0;
    return state / 2 ** 32;
  };
}

const next = repeatableNumbers(7);
const words = ['Zed', 'no!', '(Vex)', '200%', '5€', '\u{1F680}', '"Hi"', 'ok,', 'end.', '`F5`'];

function typedWords(): readonly TypedWord[] {
  return Array.from({ length: 2 + Math.floor(next() * 3) }, () => {
    const presses = styles.filter(() => next() < 0.5);
    return {
      word: words[Math.floor(next() * words.length)] ?? 'Zed',
      presses: next() < 0.5 ? presses : [...presses].reverse(),
    };
  });
}

function typedInto({ text, start }: TextSelection, added: string): TextSelection {
  const caret = start + added.length;
  return { text: text.slice(0, start) + added + text.slice(start), start: caret, end: caret };
}

function written(typed: readonly TypedWord[]): string {
  const empty: TextSelection = { text: '', start: 0, end: 0 };
  return typed.reduce((before, { word, presses }, index) => {
    const spaced = index === 0 ? before : typedInto(before, ' ');
    const pressed = presses.reduce((selection, button) => press(button, selection), spaced);
    return typedInto(pressed, word);
  }, empty).text;
}

function intendedLetters(typed: readonly TypedWord[]) {
  const on = { bold: false, italic: false };
  return typed.flatMap(({ word, presses }) => {
    for (const button of presses) {
      on[button] = !on[button];
    }
    return [...word.replace(/[^\p{L}\p{N}]/gu, '')].map((letter) => ({ letter, ...on }));
  });
}

it('gives each typed word the styles that were on', () => {
  const texts = Array.from({ length: 3000 }, typedWords);

  const wrong = texts
    .map((typed) => ({ typed, text: written(typed) }))
    .filter(({ typed, text }) => {
      const shown = lettersIn(text).map(({ letter, bold, italic }) => ({ letter, bold, italic }));
      return JSON.stringify(shown) !== JSON.stringify(intendedLetters(typed));
    });

  expect(wrong).toEqual([]);
}, 60_000);
