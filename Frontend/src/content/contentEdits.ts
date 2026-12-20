/** A text and its selection, before or after a toolbar change. */
export interface TextSelection {
  readonly text: string;
  readonly start: number;
  readonly end: number;
}

type Range = Omit<TextSelection, 'text'>;

/** The list, quote and heading markers at the start of a line. */
const lineMarkers = /^\s*(?:(?:[-*+>]|#{1,6}|\d{1,9}[.)]) )*/;

/**
 * Puts `marker` on both sides of the selected words, such as `**` for bold; with no words selected the caret ends up
 * between the two markers, ready for typing. Markdown reads no emphasis around outer spaces, across paragraphs or
 * around a list marker, so each line is marked by itself and those stay outside.
 */
export function wrap({ text, start, end }: TextSelection, marker: string): TextSelection {
  const words = selectedWords({ text, start, end });
  const ranges = words.length > 0 ? words : [{ start: end, end }];
  const marked = ranges.reduceRight(
    (body, range) =>
      body.slice(0, range.start) +
      marker +
      body.slice(range.start, range.end) +
      marker +
      body.slice(range.end),
    text,
  );
  return {
    text: marked,
    start: (ranges[0]?.start ?? end) + marker.length,
    end: (ranges.at(-1)?.end ?? end) + marker.length * (2 * ranges.length - 1),
  };
}

/** The selected words of every line, without the spaces and line markers around them. */
function selectedWords({ text, start, end }: TextSelection): readonly Range[] {
  let nextLine = start;
  return text
    .slice(start, end)
    .split('\n')
    .flatMap((line) => {
      const lineStart = nextLine;
      nextLine += line.length + 1;
      const isFromLineStart = lineStart === 0 || text[lineStart - 1] === '\n';
      const afterMarkers = isFromLineStart ? line.replace(lineMarkers, '') : line;
      const words = afterMarkers.trim();
      const wordsStart = lineStart + line.length - afterMarkers.trimStart().length;
      return words === '' ? [] : [{ start: wordsStart, end: wordsStart + words.length }];
    });
}

/**
 * Starts every line the selection touches with the prefix for its position, counting from 1. Selected lines stay
 * selected; a caret stays where it was in its line, so typing goes on.
 */
export function prefixLines(
  { text, start, end }: TextSelection,
  prefix: (position: number) => string,
): TextSelection {
  const firstLine = start === 0 ? 0 : text.lastIndexOf('\n', start - 1) + 1;
  const nextLine = text.indexOf('\n', end);
  const lastLineEnd = nextLine < 0 ? text.length : nextLine;
  const prefixed = text
    .slice(firstLine, lastLineEnd)
    .split('\n')
    .map((line, index) => prefix(index + 1) + line)
    .join('\n');
  const changed = text.slice(0, firstLine) + prefixed + text.slice(lastLineEnd);
  if (start === end) {
    const caret = start + prefix(1).length;
    return { text: changed, start: caret, end: caret };
  }
  return { text: changed, start: firstLine, end: firstLine + prefixed.length };
}
