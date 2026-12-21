import { describe, expect, it } from 'vitest';
import { lettersIn } from '../src/emphasisReading';
import { press, type TextSelection } from '../src/index';

type Style = 'bold' | 'italic';

interface EmphasisPress extends TextSelection {
  readonly button: Style;
}

/** Numbers from 0 up to 1 that are the same in every run, so that a failure can be repeated. */
function repeatableNumbers(seed: number): () => number {
  let state = seed;
  return () => {
    state = (Math.imul(state, 1_664_525) + 1_013_904_223) >>> 0;
    return state / 2 ** 32;
  };
}

const next = repeatableNumbers(57);
const below = (limit: number) => Math.floor(next() * limit);
const oneOf = <T>(choices: readonly T[]): T => choices[below(choices.length)] as T;

const plainWords = ['Zed', 'pays', '200', '(Vex)', 'dock,', 'well-known', '`code`', 'Zed'];
/** Words with Markdown or characters of their own, which a press must not break. */
const specialWords = [
  '[Vex dock](https://x.invalid)',
  '![map](m.png)',
  '_low_',
  '`co de`',
  '\\*x\\*',
  '&amp;',
  '2*3',
  '\u{1F680}',
  '(ok).',
];
let usedWords: readonly string[] = plainWords;
const words = (count: number) => Array.from({ length: count }, () => oneOf(usedWords)).join(' ');

const phraseKinds: readonly (() => string)[] = [
  () => words(1 + below(2)),
  () => `*${words(2)}*`,
  () => `**${words(2)}**`,
  () => `***${words(1)}***`,
  () => `***${words(3)}***`,
  () => `**${words(1)} *${words(1)}* ${words(1)}**`,
  () => `*${words(1)} **${words(1)}***`,
];

function generatedText(): string {
  const phrases = Array.from({ length: 1 + below(4) }, () => oneOf(phraseKinds)());
  return phrases.reduce((text, phrase) => text + oneOf([' ', ' ', ' ', '\n']) + phrase);
}

function anywhere(): EmphasisPress {
  const text = generatedText();
  const start = below(text.length);
  const end = start + 1 + below(text.length - start);
  return { button: oneOf(['bold', 'italic'] as const), text, start, end };
}

/** A selection from the start of one word to the end of the same or a later one, as a double click and drag makes. */
function wholeWords(): EmphasisPress {
  const text = generatedText();
  const found = [...text.matchAll(/[\p{L}\p{N}]+(?:-[\p{L}\p{N}]+)*/gu)];
  const first = below(found.length);
  const last = found[first + below(found.length - first)];
  return {
    button: oneOf(['bold', 'italic'] as const),
    text,
    start: found[first]?.index ?? 0,
    end: (last?.index ?? 0) + (last?.[0].length ?? 0),
  };
}

/** The styles each letter should have after a press; a selection inside code counts for all of that code. */
function intendedLetters({ button, text, start, end }: EmphasisPress) {
  const code = [...text.matchAll(/`code`/g)]
    .map(({ index }) => ({ start: index, end: index + '`code`'.length }))
    .filter((span) => span.start < end && span.end > start);
  const isSelected = (position: number) =>
    (position >= start && position < end) ||
    code.some((span) => position >= span.start && position < span.end);
  const letters = lettersIn(text);
  const removes = letters
    .filter(({ position }) => isSelected(position))
    .every((letter) => letter[button]);
  return letters.map(({ letter, bold, italic, position }) => ({
    letter,
    bold,
    italic,
    ...(isSelected(position) ? { [button]: !removes } : {}),
  }));
}

function shownLetters(text: string) {
  return lettersIn(text).map(({ letter, bold, italic }) => ({ letter, bold, italic }));
}

const hasSelectedLetter = ({ text, start, end }: EmphasisPress) =>
  /[\p{L}\p{N}]/u.test(text.slice(start, end));

const isWrong = (selection: EmphasisPress) =>
  JSON.stringify(shownLetters(press(selection.button, selection).text)) !==
  JSON.stringify(intendedLetters(selection));

const shown = (selection: EmphasisPress) => ({
  ...selection,
  result: press(selection.button, selection).text,
});

// Thousands of presses take longer than Vitest's 5 seconds on a busy machine, with coverage on.
describe('bold and italic on generated texts', { timeout: 60_000 }, () => {
  it('give the style to whole selected words and change no other letter', () => {
    const presses = Array.from({ length: 3000 }, wholeWords);

    expect(presses.filter(isWrong).map(shown)).toEqual([]);
  });

  it('give the style to any selected letters, or leave the text as it is', () => {
    const presses = Array.from({ length: 3000 }, anywhere).filter(hasSelectedLetter);

    const changed = presses.filter(({ button, ...selection }) => {
      return press(button, selection).text !== selection.text;
    });

    expect(changed.filter(isWrong).map(shown)).toEqual([]);
  });

  it('break no link, picture, code or other style in a text that has them', () => {
    usedWords = [...plainWords, ...specialWords];
    const presses = Array.from({ length: 5000 }, anywhere).filter(hasSelectedLetter);
    usedWords = plainWords;
    const kept = (text: string, button: Style) =>
      JSON.stringify(
        shownLetters(text).map(({ letter, bold, italic }) => [
          letter,
          button === 'bold' ? italic : bold,
        ]),
      );

    const broken = presses.filter(
      (selection) =>
        kept(press(selection.button, selection).text, selection.button) !==
        kept(selection.text, selection.button),
    );

    expect(broken.map(shown)).toEqual([]);
  });

  it('change no letter but the one typed next when pressed at a caret, once or twice', () => {
    // Asterisks that are text, as in `2*3`, can pair with marks that are still empty: SPEC-57 names that limit.
    usedWords = [...plainWords, ...specialWords.filter((word) => !word.includes('*'))];
    const presses = Array.from({ length: 3000 }, anywhere).map((selection) => ({
      ...selection,
      end: selection.start,
    }));
    usedWords = plainWords;
    const othersWith = (typed: string, { text, start }: TextSelection) =>
      JSON.stringify(
        shownLetters(text.slice(0, start) + typed + text.slice(start)).filter(
          ({ letter }) => letter !== 'Q',
        ),
      );
    // Beside punctuation Markdown may read marks only next to a space, so a word typed there can need one.
    const isBroken = (before: string, after: TextSelection) =>
      after.text !== before &&
      ['Q', ' Q', 'Q ', ' Q '].every(
        (typed) => othersWith(typed, after) !== JSON.stringify(shownLetters(before)),
      );

    const broken = presses.filter((selection) => {
      const once = press(selection.button, selection);
      const twice = press(selection.button, once);
      return isBroken(selection.text, once) || isBroken(selection.text, twice);
    });

    expect(broken.map(shown)).toEqual([]);
  });

  it('give all letters their styles back when pressed twice at a caret inside a word', () => {
    const presses = Array.from({ length: 3000 }, anywhere)
      .filter(({ text, start }) => /[a-z]{2}/i.test(text.slice(Math.max(0, start - 1), start + 1)))
      .filter(({ text, start }) => (text.slice(0, start).match(/`/g)?.length ?? 0) % 2 === 0)
      .map((selection) => ({ ...selection, end: selection.start }));

    const lost = presses.filter((selection) => {
      const twice = press(selection.button, press(selection.button, selection));
      const wordsBefore = ({ text, start }: TextSelection) =>
        text.slice(0, start).replaceAll('*', '');
      return (
        JSON.stringify(shownLetters(twice.text)) !== JSON.stringify(shownLetters(selection.text)) ||
        wordsBefore(twice) !== wordsBefore(selection)
      );
    });

    expect(lost.map(shown)).toEqual([]);
  });

  it('end the phrase again when a word and a space are typed between two presses', () => {
    const phrases = ['Zed', 'Zed pays', 'Zed pays Vex now'].flatMap((phrase) =>
      ['', '*', '**', '***'].flatMap((marks) =>
        ['', ' end'].map((after) => marks + phrase + marks + after),
      ),
    );
    const presses = phrases.flatMap((text) =>
      [...text.matchAll(/(?<= )[a-z]/gi)].flatMap(({ index }) =>
        (['bold', 'italic'] as const).map((button) => ({ button, text, start: index, end: index })),
      ),
    );
    const typed = (word: string, { text, start }: TextSelection) => ({
      text: text.slice(0, start) + word + text.slice(start),
      start: start + word.length,
      end: start + word.length,
    });

    const wrong = presses.filter((selection) => {
      const { button } = selection;
      const ended = press(button, typed('X ', press(button, selection)));
      const expected = shownLetters(typed('XY', selection).text).map((letter) =>
        letter.letter === 'X' ? { ...letter, [button]: !letter[button] } : letter,
      );
      return JSON.stringify(shownLetters(typed('Y', ended).text)) !== JSON.stringify(expected);
    });

    expect(wrong.map(shown)).toEqual([]);
  });

  it('end one style and keep the other when a word is typed in both, then end that or start again', () => {
    const styles = ['bold', 'italic'] as const;
    const presses = ['Zed', 'no!', '(Vex)', '200%', '5€', '\u{1F680}', '"Hi"'].flatMap((word) =>
      ['', ' '].flatMap((space) =>
        ['', 'ok '].flatMap((before) =>
          ['', ' end'].flatMap((after) =>
            styles.flatMap((outer) =>
              styles.map((ended) => ({ word, space, before, after, outer, ended })),
            ),
          ),
        ),
      ),
    );
    const typed = (word: string, { text, start }: TextSelection) => ({
      text: text.slice(0, start) + word + text.slice(start),
      start: start + word.length,
      end: start + word.length,
    });

    const wrong = presses.flatMap(({ word, space, before, after, outer, ended }) => {
      const inner = outer === 'bold' ? 'italic' : 'bold';
      const opened = typed(before, press(outer, { text: after, start: 0, end: 0 }));
      const written = typed(word + space, press(inner, opened));
      const result = press(ended, written);
      const other = ended === 'bold' ? 'italic' : 'bold';
      const both = press(other, result);
      const again = press(ended, space === '' ? typed(' ', result) : result);
      const stylesOf = (gap: string, next: TextSelection) => {
        const letter = shownLetters(typed(gap + 'Q', next).text).find((one) => one.letter === 'Q');
        return { ended: letter?.[ended], other: letter?.[other] };
      };
      const gap = space === '' ? ' ' : '';
      const shownStyles = [stylesOf(gap, result), stylesOf(gap, both), stylesOf('', again)];
      const expected = [
        { ended: false, other: true },
        { ended: false, other: false },
        { ended: true, other: true },
      ];
      const isRight = JSON.stringify(shownStyles) === JSON.stringify(expected);
      return isRight ? [] : [{ written, result, both, again }];
    });

    expect(wrong).toEqual([]);
  });

  it('give their second press the letters their styles back when they added a style', () => {
    const adding = Array.from({ length: 3000 }, wholeWords).filter(({ button, text, start, end }) =>
      lettersIn(text)
        .filter(({ position }) => position >= start && position < end)
        .every((letter) => !letter[button]),
    );

    const lost = adding.filter((selection) => {
      const twice = press(selection.button, press(selection.button, selection)).text;
      return JSON.stringify(shownLetters(twice)) !== JSON.stringify(shownLetters(selection.text));
    });

    expect(lost.map(shown)).toEqual([]);
  });
});
