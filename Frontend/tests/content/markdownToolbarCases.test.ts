import cases from 'markdown-toolbar-actions/cases.json';
import { press, type Button, type TextSelection } from 'markdown-toolbar-actions';
import { describe, expect, it } from 'vitest';

// The Management application runs these cases through the bundled file, whose parser was fixed when the package was
// published. The web client resolves the parser from its own lockfile, so these cases prove both toolbars still agree
// after a parser update (SPEC-60).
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

describe('the shared toolbar cases with the web client’s installed parser', () => {
  it.each(toolbarCases)('$name', (toolbarCase) => {
    expect(comparable(pressed(toolbarCase), toolbarCase)).toEqual(toolbarCase.expected);
  });
});
