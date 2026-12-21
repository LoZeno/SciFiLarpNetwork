import { startOfLine } from './lines';
import { marksOf, type MarkdownMarks, type Range } from './markdownTree';

/** A line that ends the paragraph before it, also inside a quote. */
const blankLine = /^[\s>]*$/;

/** The lines around a position up to the blank lines before and after them, or null on a blank line. */
export function paragraphAround(text: string, position: number): Range | null {
  let start = startOfLine(text, position);
  let end = endOfLine(text, position);
  if (blankLine.test(text.slice(start, end))) {
    return null;
  }
  while (start > 0) {
    const before = startOfLine(text, start - 1);
    if (blankLine.test(text.slice(before, start - 1))) {
      break;
    }
    start = before;
  }
  while (end < text.length) {
    const after = endOfLine(text, end + 1);
    if (blankLine.test(text.slice(end + 1, after))) {
      break;
    }
    end = after;
  }
  return { start, end };
}

/** Whether Markdown finds the same in a part of a text as in that part alone, which is much faster to read. */
export function readsAlone(text: string, part: Range): boolean {
  const alone = text.slice(part.start, part.end);
  return (
    JSON.stringify(marksWithin(marksOf(text), part)) ===
    JSON.stringify(marksWithin(marksOf(alone), { start: 0, end: alone.length }))
  );
}

/** What Markdown finds around a part of a text, which stays the same when only that part changes. */
export function readingAround(text: string, part: Range): string {
  // A list or a quote can end inside the part, or go on after it.
  const moved = (position: number) => {
    if (position <= part.start) {
      return position;
    }
    return position < part.end ? 'inside' : `end + ${position - part.end}`;
  };
  const { others, untouchable } = marksOf(text);
  return JSON.stringify(
    [...others, ...untouchable]
      .filter(({ start, end }) => start < part.start || end > part.end)
      .map((range) => ({ ...range, start: moved(range.start), end: moved(range.end) })),
  );
}

/** The marks that touch a part of the text, counted from its start, without the lists and quotes around all of it. */
function marksWithin(marks: MarkdownMarks, part: Range): unknown {
  const isInside = ({ start, end }: Range) => start < part.end && part.start < end;
  const moved = <T extends Range>(range: T): T => ({
    ...range,
    start: Math.max(range.start, part.start) - part.start,
    end: Math.min(range.end, part.end) - part.start,
  });
  const within = (ranges: readonly Range[]) => ranges.filter(isInside).map(moved);
  return {
    phrases: marks.phrases
      .filter(({ open, close }) => isInside({ start: open.start, end: close.end }))
      .map(({ marker, open, close }) => ({ marker, open: moved(open), close: moved(close) })),
    untouchable: within(marks.untouchable),
    addresses: within(marks.addresses),
    atoms: within(marks.atoms),
    wrappers: within(marks.wrappers),
    others: within(marks.others.filter(({ start, end }) => start > part.start || end < part.end)),
  };
}

function endOfLine(text: string, position: number): number {
  const end = text.indexOf('\n', position);
  return end < 0 ? text.length : end;
}
