import { wrap } from './emphasis';
import { prefixLines } from './linePrefixes';
import { forgetMarks } from './markdownTree';
import type { TextSelection } from './textSelection';

/** The buttons of the formatting toolbar. */
export const buttons = ['bold', 'italic', 'heading', 'bulletedList', 'numberedList'] as const;

export type Button = (typeof buttons)[number];

const actions: Readonly<Record<Button, (selection: TextSelection) => TextSelection>> = {
  bold: (selection) => wrap(selection, '**'),
  italic: (selection) => wrap(selection, '*'),
  heading: (selection) => prefixLines(selection, () => '## '),
  bulletedList: (selection) => prefixLines(selection, () => '- '),
  numberedList: (selection) => prefixLines(selection, (position) => `${position}. `),
};

/**
 * Presses a toolbar button on a text and its selection, and returns the new text and the selection to show. The
 * selection may be given backwards or past the end of the text; the result always has `start <= end`.
 */
export function press(button: Button, { text, start, end }: TextSelection): TextSelection {
  const action = actions[button];
  if (action === undefined) {
    throw new RangeError(`Unknown toolbar button: ${String(button)}`);
  }
  const from = clamp(Math.min(start, end), text.length);
  const to = clamp(Math.max(start, end), text.length);
  try {
    return action({ text, start: from, end: to });
  } finally {
    forgetMarks();
  }
}

function clamp(position: number, length: number): number {
  return Math.min(Math.max(position, 0), length);
}
