/** A text and its selection, before or after a toolbar change. */
export interface TextSelection {
  readonly text: string;
  readonly start: number;
  readonly end: number;
}

/**
 * Puts `marker` on both sides of the selection, such as `**` for bold; with nothing selected the caret ends up between
 * the two markers, ready for typing.
 */
export function wrap({ text, start, end }: TextSelection, marker: string): TextSelection {
  return {
    text: `${text.slice(0, start)}${marker}${text.slice(start, end)}${marker}${text.slice(end)}`,
    start: start + marker.length,
    end: end + marker.length,
  };
}

/** Starts every line the selection touches with the prefix for its position, counting from 1. */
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
  return {
    text: text.slice(0, firstLine) + prefixed + text.slice(lastLineEnd),
    start: firstLine,
    end: firstLine + prefixed.length,
  };
}
