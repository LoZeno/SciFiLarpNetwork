import { describe, expect, it } from 'vitest';
import { press, type Button, type TextSelection } from '../src/index';
import cases from './cases.json';

interface ToolbarCase {
  readonly name: string;
  readonly button: Button;
  readonly text: string;
  readonly start: number;
  readonly end: number;
  readonly presses?: number;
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

describe('shared toolbar cases', () => {
  it.each(toolbarCases)('$name', (toolbarCase) => {
    expect(comparable(pressed(toolbarCase), toolbarCase)).toEqual(toolbarCase.expected);
  });

  it('names every case once', () => {
    const names = toolbarCases.map((toolbarCase) => toolbarCase.name);

    expect(new Set(names).size).toBe(names.length);
  });
});
