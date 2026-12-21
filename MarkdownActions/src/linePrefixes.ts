import { startOfLine, wordLines } from './lines';
import { marksOf, type NamedRange, type Range } from './markdownTree';
import {
  columnIn,
  firstMarker,
  indentedTo,
  markedLine,
  markerKind,
  markerWidth,
  widthOf,
  type MarkedLine,
} from './markedLine';
import type { TextSelection } from './textSelection';

/** Markdown reads a marker after more spaces than this as code, or as words of the line above. */
const widestIndent = 3;

/**
 * Starts every line the selection touches with the prefix for its position, counting from 1 in each list, in place of
 * the list or heading markers it has; when all of them have this kind of marker, takes it away. Blank lines between
 * selected ones, dividers and code blocks get no prefix. What a list item holds stays in it when its marker becomes
 * wider or narrower. Selected lines stay selected; a caret stays where it was in its words, so typing goes on.
 */
export function prefixLines(
  selection: TextSelection,
  prefix: (position: number) => string,
): TextSelection {
  const { text, start, end } = selection;
  const firstLine = startOfLine(text, start);
  const endsAfterLine = end > start && text[end - 1] === '\n';
  const lastLineEnd = endOfLine(text, endsAfterLine ? end - 1 : end);
  const isOneLine = !text.slice(firstLine, lastLineEnd).includes('\n');
  // A heading always takes the place of the item, so it leaves nothing to put back for the lines the item held.
  const isHeading = prefix(1).startsWith('#');
  const lines = wordLines(text)
    .filter((line) => line.end >= firstLine && line.end <= lastLineEnd)
    .map((line) => markedLine(text, { start: startOfLine(text, line.end), end: line.end }))
    .filter((line) => isOneLine || text.slice(line.start, line.end).trim() !== '')
    .filter((line) => !isUnderline(text, line))
    .filter((line) => isHeading || !isCodeOutsideItem(text, line, firstLine));
  if (lines.length === 0) {
    return selection;
  }
  const kind = markerKind(prefix(1));
  const change: Change = {
    selected: { start: firstLine, end: lastLineEnd },
    lines: new Map(lines.map((line) => [line.start, line])),
    kind,
    prefix: lines.every((line) => markerKind(line.markers) === kind) ? null : prefix,
  };
  const changed = changedLines(text, change, new Map());
  const widest = change.prefix === null ? widestColumns(changed) : new Map<number, number>();
  return selectionIn(widest.size === 0 ? changed : changedLines(text, change, widest), selection);
}

/** With a marker on the line above, Markdown no longer reads this as the underline of a heading. */
function isUnderline(text: string, { start, markers, words }: MarkedLine): boolean {
  const lineAbove = text.slice(startOfLine(text, start - 1), Math.max(0, start - 1));
  const isDashes = /^-+\s*$/.test(words) && lineAbove.trim() !== '';
  return markers === '' && (isDashes || /^=+\s*$/.test(words));
}

/**
 * Whether only the marker of a selected item keeps Markdown from reading the line as code: when the press takes that
 * marker away the line is code again, as it was before a press that added it.
 */
function isCodeOutsideItem(text: string, line: MarkedLine, firstLine: number): boolean {
  if (line.markers !== '' || columnIn(line, line.quotes.length) <= widestIndent) {
    return false;
  }
  const isInSelectedItem = marksOf(text).others.some(
    ({ name, start, end }) =>
      name === 'ListItem' && firstLine <= start && start < line.start && line.start < end,
  );
  return isInSelectedItem && startsParagraph(text, line);
}

/** Whether a blank line stands before the lines without a marker that this one goes on from. */
function startsParagraph(text: string, line: MarkedLine): boolean {
  let { start } = line;
  while (start > 0) {
    const end = start - 1;
    start = startOfLine(text, end);
    const { markers, words } = markedLine(text, { start, end });
    if (markers !== '' || words.trim() === '') {
      return markers === '';
    }
  }
  return false;
}

interface Change {
  /** From the start of the first selected line to the end of the last one. */
  readonly selected: Range;
  /** The lines that get or lose a prefix, by where they start. */
  readonly lines: ReadonlyMap<number, MarkedLine>;
  readonly kind: string;
  /** Null when the press takes the markers away. */
  readonly prefix: ((position: number) => string) | null;
}

/** A line before and after the change, with how much of it stands before its words. */
interface ChangedLine {
  readonly before: Range;
  readonly beforeWords: number;
  readonly after: Range;
  readonly afterWords: number;
  readonly hasPrefixChanged: boolean;
}

interface ChangedText {
  readonly text: string;
  readonly change: Change;
  readonly lines: readonly ChangedLine[];
}

/** A list item, or the whole of a quote or of the text, that holds the lines indented as far as its words. */
interface Holder {
  /** How many quotes it is in. */
  readonly depth: number;
  readonly column: number;
  readonly newColumn: number;
  /** Where the item ends in the text as it was; lines after that are not moved with it. */
  readonly end: number;
  items: number;
}

/** Changes the lines, indenting each no further than its widest column. */
function changedLines(
  text: string,
  change: Change,
  widest: ReadonlyMap<number, number>,
): ChangedText {
  const { selected, lines } = change;
  const items = marksOf(text).others.filter(({ name }) => name === 'ListItem');
  const itemsByLine = new Map(
    items
      .map((item) => [startOfLine(text, item.start), item] as const)
      .filter(([start]) => lines.has(start))
      .reverse(),
  );
  const holders = [wholeOf(0), ...itemsAround(text, items, selected.start)];
  const last = [...itemsByLine.values()].reduce((end, item) => Math.max(end, item.end), 0);
  const end = endOfLine(text, Math.max(selected.end, last));
  let result = text.slice(0, selected.start);
  const changed: ChangedLine[] = [];
  for (let start = selected.start; start <= end;) {
    const before = { start, end: endOfLine(text, start) };
    const line = lines.get(start);
    const head =
      line === undefined
        ? movedLine(markedLine(text, before), holders)
        : prefixedLine(line, change, holders, itemsByLine.get(start)?.end ?? 0, widest.get(start));
    const after = { start: result.length, end: result.length + head.written.length };
    changed.push({
      before,
      beforeWords: before.end - before.start - (head.written.length - head.afterWords),
      after,
      afterWords: head.afterWords,
      hasPrefixChanged: line !== undefined,
    });
    result += head.written + text.slice(before.end, before.end + 1);
    start = before.end + 1;
  }
  return { text: result + text.slice(end + 1), change, lines: changed };
}

interface WrittenLine {
  readonly written: string;
  /** How much of it stands before the words that were there. */
  readonly afterWords: number;
}

function prefixedLine(
  line: MarkedLine,
  { kind, prefix }: Change,
  holders: Holder[],
  end: number,
  widest = Infinity,
): WrittenLine {
  const depth = line.quotes.length;
  leaveHolders(line, holders);
  const moved = movedWith(line, holders);
  if ((holders.at(-1)?.depth ?? 0) < depth) {
    holders.push(wholeOf(depth));
  }
  const holder = holders.at(-1) ?? wholeOf(depth);
  const old = firstMarker(line.markers);
  const kept = markerKind(line.markers) === kind ? line.markers.slice(old.length) : '';
  const column = columnIn(line, depth);
  if (prefix === null) {
    return writtenLine(indentedTo(line, depth, Math.min(column, widest)), kept);
  }
  if (kind.startsWith('#')) {
    return headingLine(moved, holder, prefix(1) + kept);
  }
  holder.items += 1;
  const marker = prefix(holder.items);
  const movedColumn = column + holder.newColumn - holder.column;
  const newColumn = clamp(movedColumn, holder.newColumn, holder.newColumn + widestIndent);
  const width = markerWidth(marker, line.words);
  const oldWidth = /^[^#]/.test(old) ? markerWidth(old, line.words) : width;
  holders.push({
    depth,
    column: column + oldWidth,
    newColumn: newColumn + width,
    end,
    items: 0,
  });
  return writtenLine(indentedTo(moved, depth, newColumn), marker + kept);
}

/** A heading holds no lines, so its marker goes before spaces that would make it code. */
function headingLine(line: MarkedLine, holder: Holder, marker: string): WrittenLine {
  const column = columnIn(line, line.quotes.length);
  const isCode = column > holder.newColumn + widestIndent;
  // As spaces, since the marker can come in the middle of a tab.
  const before = isCode ? ' '.repeat(holder.newColumn) : line.indent;
  const spaces = isCode ? ' '.repeat(column - holder.newColumn) : '';
  return writtenLine(
    { ...line, indent: before, words: spaces + line.words },
    marker,
    line.markers === '' ? 0 : spaces.length,
  );
}

function writtenLine(line: MarkedLine, markers: string, spaces = 0): WrittenLine {
  const head = line.quotes.join('') + line.indent + markers;
  return { written: head + line.words, afterWords: head.length + spaces };
}

/** A line without a prefix of its own, which moves with the innermost item that holds it. */
function movedLine(line: MarkedLine, holders: readonly Holder[]): WrittenLine {
  const isBlank = line.markers + line.words.trim() === '';
  const around = holders.filter((one) => line.start < one.end && holds(one, line));
  return writtenLine(isBlank ? line : movedWith(line, around), line.markers);
}

/** Moves a line as far as the words of the items around it; an item can hold a quote with a list of its own. */
function movedWith(line: MarkedLine, holders: readonly Holder[]): MarkedLine {
  const innermost = new Map(holders.map((holder) => [holder.depth, holder]));
  return [...innermost.values()].reduce(
    (moved, { depth, column, newColumn }) =>
      indentedTo(moved, depth, columnIn(line, depth) + newColumn - column),
    line,
  );
}

function leaveHolders(line: MarkedLine, holders: Holder[]): void {
  // A quote can hold the line while the item that the quote is in does not.
  const left = holders.findIndex(
    (holder) => !holds(holder, line) || (holder.end > 0 && holder.end <= line.start),
  );
  if (left > 0) {
    holders.length = left;
  }
}

function holds({ depth, column }: Holder, line: MarkedLine): boolean {
  return depth <= line.quotes.length && columnIn(line, depth) >= column;
}

function wholeOf(depth: number): Holder {
  return { depth, column: 0, newColumn: 0, end: 0, items: 0 };
}

/** The list items that start before a position and end after it, the outermost first. */
function itemsAround(text: string, items: readonly NamedRange[], position: number): Holder[] {
  return items
    .filter(({ start, end }) => start < position && position < end)
    .map(({ start, end }) => {
      const lineStart = startOfLine(text, start);
      const { quotes } = markedLine(text, { start: lineStart, end: start });
      // The parser can start an item before the spaces that stand in front of its marker.
      const { indent, markers, words } = markedLine(text, { start, end: endOfLine(text, start) });
      const before = widthOf(text.slice(lineStart, start + indent.length));
      const inQuotes = before - widthOf(quotes.join(''));
      const column = inQuotes + markerWidth(firstMarker(markers), words);
      return { depth: quotes.length, column, newColumn: column, end, items: 0 };
    });
}

/** How far each line that lost its marker may be indented, where its spaces now make it code. */
function widestColumns({ text, lines }: ChangedText): ReadonlyMap<number, number> {
  const blocks = marksOf(text).others.filter(({ name }) => name === 'CodeBlock');
  return new Map(
    lines
      .filter(({ hasPrefixChanged }) => hasPrefixChanged)
      .flatMap(({ before, after }) => {
        const block = blocks.find(({ start, end }) => start < after.end && after.start < end);
        if (block === undefined) {
          return [];
        }
        const lineStart = startOfLine(text, block.start);
        const { quotes } = markedLine(text, { start: lineStart, end: block.start });
        const column = block.start - lineStart - quotes.join('').length;
        return [[before.start, column - 1] as const];
      }),
  );
}

function selectionIn(
  { text, change, lines }: ChangedText,
  { start, end }: TextSelection,
): TextSelection {
  const { selected, prefix } = change;
  if (start !== end) {
    const last = lines.find(({ before }) => before.end === selected.end);
    return { text, start: selected.start, end: last?.after.end ?? selected.end };
  }
  const line = lines[0];
  if (line === undefined) {
    return { text, start, end };
  }
  const { before, beforeWords, after, afterWords } = line;
  const position = start - before.start;
  const isInWords = position >= beforeWords;
  const inHead = prefix === null ? Math.min(position, afterWords) : afterWords;
  const caret = after.start + (isInWords ? position - beforeWords + afterWords : inHead);
  return { text, start: caret, end: caret };
}

function endOfLine(text: string, position: number): number {
  const end = text.indexOf('\n', position);
  return end < 0 ? text.length : end;
}

function clamp(value: number, least: number, most: number): number {
  return Math.min(Math.max(value, least), most);
}
