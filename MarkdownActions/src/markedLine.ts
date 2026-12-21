import type { Range } from './markdownTree';

const quoteMarker = /^[^\S\r\n]*> ?/;
const spacesBefore = /^[^\S\r\n]*/;

/** The list and heading markers at the start of a line; a number after another marker is text. */
const markersOfLine = /^(?:(?:[-*+]|#{1,6}|\d{1,9}[.)]) (?:(?:[-*+]|#{1,6}) )*)?/;

/** Markdown counts more spaces than these after a list marker as part of the item's words. */
const widestGap = 4;

/** A line of a text as its quote markers, the spaces after them, its list and heading markers and its words. */
export interface MarkedLine extends Range {
  readonly quotes: readonly string[];
  readonly indent: string;
  readonly markers: string;
  readonly words: string;
}

export function markedLine(text: string, { start, end }: Range): MarkedLine {
  const quotes: string[] = [];
  let rest = text.slice(start, end);
  for (let quote = quoteMarker.exec(rest); quote !== null; quote = quoteMarker.exec(rest)) {
    quotes.push(quote[0]);
    rest = rest.slice(quote[0].length);
  }
  const indent = spacesBefore.exec(rest)?.[0] ?? '';
  const marked = rest.slice(indent.length);
  const markers = markersOfLine.exec(marked)?.[0] ?? '';
  return { start, end, quotes, indent, markers, words: marked.slice(markers.length) };
}

/** The same text for every bullet and for every number, so `* ` counts as the `- ` of the bulleted list button. */
export function markerKind(markers: string): string {
  return firstMarker(markers)
    .replace(/^\d+[.)]/, '1.')
    .replace(/^[*+]/, '-');
}

export function firstMarker(markers: string): string {
  return markers.slice(0, markers.indexOf(' ') + 1);
}

/** The width of a list marker with the spaces after it, which is how far the lines it holds are indented. */
export function markerWidth(marker: string, words: string): number {
  const more = words.length - words.replace(/^ +/, '').length;
  return marker.length + (more < widestGap ? more : 0);
}

/** How far a line is indented inside a number of its quotes. */
export function columnIn(line: MarkedLine, depth: number): number {
  const before = widthOf(line.quotes.slice(0, depth).join(''));
  return widthOf(spacesIn(line, depth), before);
}

/** The line's quote markers and indent, with the spaces inside a number of its quotes as wide as asked. */
export function indentedTo(line: MarkedLine, depth: number, column: number): MarkedLine {
  const spaces = spacesIn(line, depth);
  if (columnIn(line, depth) === column) {
    return line;
  }
  const widened = ' '.repeat(column);
  const quote = line.quotes[depth];
  if (quote === undefined) {
    return { ...line, indent: widened };
  }
  const quotes = [...line.quotes];
  quotes[depth] = widened + quote.slice(spaces.length);
  return { ...line, quotes };
}

function spacesIn({ quotes, indent }: MarkedLine, depth: number): string {
  return spacesBefore.exec(quotes[depth] ?? indent)?.[0] ?? '';
}

/** How wide a part of a line is; Markdown reads a tab as the spaces up to the next multiple of four in the line. */
export function widthOf(part: string, before = 0): number {
  let column = before;
  for (const character of part) {
    column += character === '\t' ? 4 - (column % 4) : 1;
  }
  return column - before;
}
