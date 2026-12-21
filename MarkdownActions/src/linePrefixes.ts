import { startOfLine, wordLines } from './lines';
import { marksOf, type Range } from './markdownTree';
import type { TextSelection } from './textSelection';

/**
 * A line's quote markers, which stay first, the spaces after them, and its list and heading markers; a number after
 * another marker is text.
 */
const listMarkers = /^((?:\s*> ?)*)(\s*)((?:(?:[-*+]|#{1,6}|\d{1,9}[.)]) (?:(?:[-*+]|#{1,6}) )*)?)/;

/** Markdown reads a marker after more spaces than this only inside another list item. */
const widestIndent = 3;

/**
 * Starts every line the selection touches with the prefix for its position, counting from 1, in place of the list or
 * heading markers it has; when all of them have this kind of marker, takes it away. Blank lines between selected ones,
 * dividers and code blocks stay as they are. Selected lines stay selected; a caret stays where it was in its line, so
 * typing goes on.
 */
export function prefixLines(
  { text, start, end }: TextSelection,
  prefix: (position: number) => string,
): TextSelection {
  const firstLine = startOfLine(text, start);
  const endsAfterLine = end > start && text[end - 1] === '\n';
  const nextLine = text.indexOf('\n', endsAfterLine ? end - 1 : end);
  const lastLineEnd = nextLine < 0 ? text.length : nextLine;
  const isOneLine = !text.slice(firstLine, lastLineEnd).includes('\n');
  const lines = wordLines(text)
    .filter((line) => line.end >= firstLine && line.end <= lastLineEnd)
    .map((line) => markedLine(text, line.end))
    .filter((line) => isOneLine || text.slice(line.start, line.end).trim() !== '');
  if (lines.length === 0) {
    return { text, start, end };
  }
  const kind = markerKind(prefix(1));
  const removes = lines.every((line) => markerKind(line.markers) === kind);
  let changed = '';
  let copied = 0;
  lines.forEach((line, index) => {
    const isSameKind = markerKind(line.markers) === kind;
    const replaced = isSameKind ? line.markers.indexOf(' ') + 1 : line.markers.length;
    const isNested = isInListItem(text, line) || lines.slice(0, index).some(isLessIndented(line));
    const staysIndented = line.markers !== '' || line.indent <= widestIndent || isNested;
    const markersStart = line.start + line.quotes + (staysIndented ? line.indent : 0);
    changed += text.slice(copied, markersStart) + (removes ? '' : prefix(index + 1));
    copied = markersStart + replaced;
  });
  changed += text.slice(copied);
  const grown = changed.length - text.length;
  if (start === end) {
    const caret = Math.max(firstLine, start + grown);
    return { text: changed, start: caret, end: caret };
  }
  return { text: changed, start: firstLine, end: lastLineEnd + grown };
}

interface MarkedLine extends Range {
  readonly quotes: number;
  readonly indent: number;
  readonly markers: string;
}

function markedLine(text: string, end: number): MarkedLine {
  const start = startOfLine(text, end);
  const [, quotes = '', indent = '', markers = ''] = listMarkers.exec(text.slice(start, end)) ?? [];
  return { start, end, quotes: quotes.length, indent: indent.length, markers };
}

/** Whether a list item that starts on an earlier line holds the line, so that a marker after its indent nests in it. */
function isInListItem(text: string, line: MarkedLine): boolean {
  return marksOf(text).others.some(
    ({ name, start, end }) => name === 'ListItem' && start < line.start && line.start < end,
  );
}

function isLessIndented(line: MarkedLine): (other: MarkedLine) => boolean {
  return (other) => other.indent < line.indent;
}

/** The same text for every bullet and for every number, so `* ` counts as the `- ` of the bulleted list button. */
function markerKind(markers: string): string {
  const first = markers.slice(0, markers.indexOf(' ') + 1);
  return first.replace(/^\d+[.)]/, '1.').replace(/^[*+]/, '-');
}
