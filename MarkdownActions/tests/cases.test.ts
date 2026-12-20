import { describe, expect, it } from 'vitest';
import { lettersIn } from '../src/emphasisReading';
import { press, type Button, type TextSelection } from '../src/index';
import cases from './cases.json';

interface ToolbarCase {
  readonly name: string;
  readonly button: Button;
  readonly text: string;
  readonly start: number;
  readonly end: number;
  readonly presses?: number;
  /** Whether the result's marks must give the selected letters the button's style and change no other letter. */
  readonly wellFormed?: boolean;
  readonly expected: { readonly text: string; readonly start?: number; readonly end?: number };
}

const toolbarCases = cases as readonly ToolbarCase[];

function pressed({ button, text, start, end, presses = 1 }: ToolbarCase): TextSelection {
  let result: TextSelection = { text, start, end };
  for (let count = 0; count < presses; count += 1) {
    result = press(button, result);
  }
  return result;
}

function comparable(result: TextSelection, { expected }: ToolbarCase) {
  return expected.start === undefined ? { text: result.text } : result;
}

/** The letters of the case's text as they should look after the press: the selected ones gain the button's style. */
function intendedLetters({ button, text, start, end }: ToolbarCase) {
  return lettersIn(text).map(({ letter, bold, italic, position }) => {
    const selected = position >= start && position < end;
    return {
      letter,
      bold: bold || (selected && button === 'bold'),
      italic: italic || (selected && button === 'italic'),
    };
  });
}

function shownLetters(text: string) {
  return lettersIn(text).map(({ letter, bold, italic }) => ({ letter, bold, italic }));
}

const withoutAsterisks = (text: string) => text.replaceAll('*', '');

const emphasisButtons: readonly Button[] = ['bold', 'italic'];

/** Each case's text pressed with each style, once with all of it selected and once with the case's own selection. */
const emphasisPresses = toolbarCases.flatMap(({ name, text, start, end }) =>
  emphasisButtons.flatMap((button) => [
    { name: `${button}, all of: ${name}`, button, text, start: 0, end: text.length },
    { name: `${button}, the selection of: ${name}`, button, text, start, end },
  ]),
);

describe('shared toolbar cases', () => {
  it.each(toolbarCases)('$name', (toolbarCase) => {
    expect(comparable(pressed(toolbarCase), toolbarCase)).toEqual(toolbarCase.expected);
  });

  it.each(toolbarCases.filter((toolbarCase) => toolbarCase.wellFormed === true))(
    'styles only the selected letters: $name',
    (toolbarCase) => {
      expect(shownLetters(toolbarCase.expected.text)).toEqual(intendedLetters(toolbarCase));
    },
  );

  it.each(emphasisPresses)(
    'bold and italic only add or take away asterisks: $name',
    (selection) => {
      expect(withoutAsterisks(press(selection.button, selection).text)).toBe(
        withoutAsterisks(selection.text),
      );
    },
  );

  it('names every case once', () => {
    const names = toolbarCases.map((toolbarCase) => toolbarCase.name);

    expect(new Set(names).size).toBe(names.length);
  });
});
