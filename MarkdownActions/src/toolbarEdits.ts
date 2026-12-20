import { marksOf, type Range } from './markdownTree';

/** A text and its selection, before or after a toolbar change. */
export interface TextSelection {
  readonly text: string;
  readonly start: number;
  readonly end: number;
}

/** The list, quote and heading markers at the start of a line. */
const lineMarkers = /^\s*(?:(?:[-*+>]|#{1,6}|\d{1,9}[.)]) )*/;
/**
 * A line's quote markers, which stay first, the spaces after them, and its list and heading markers; a number after
 * another marker is text.
 */
const listMarkers = /^((?:\s*> ?)*)(\s*)((?:(?:[-*+]|#{1,6}|\d{1,9}[.)]) (?:(?:[-*+]|#{1,6}) )*)?)/;
/** The asterisks that stand together, without those written as text with a backslash. */
const asteriskRuns = /(?<![\\*])\*+/g;
/** What a phrase can start or end with: letters, digits, pictures, code and other markers, or text after a backslash. */
const phraseParts = /\\[^\p{L}\p{N}]|!\[[^\]]*\](?:\([^)]*\)|\[[^\]]*\])|[\p{L}\p{N}*`]/gu;

/**
 * Words and the number of asterisks to keep in mind on each side of them: 1 is italic, 2 is bold, 3 is both. Those of the
 * pressed button count only when they belong together.
 */
interface EmphasisedWords extends Range {
  readonly asterisks: number;
}

/** New text from `start` to `end` around some words: `open` before them and `close` after them. */
interface Edges extends Range {
  readonly open: string;
  readonly words: string;
  readonly close: string;
}

/**
 * Puts `marker` on both sides of the selected words, `**` for bold or `*` for italic, or takes it away when all of them
 * have it, also when the marked phrase is longer; words beside a marked phrase join it, and marks of the same kind among
 * the words go. With nothing but spaces selected
 * the caret ends up between the two markers, ready for typing, and pressed again after the typed words it goes past the
 * second one. Markdown reads no emphasis around outer spaces, across paragraphs or around a list marker, so each line is
 * marked by itself and those stay outside. Pictures, dividers and code blocks stay as they are, and inline code is marked
 * whole, from outside its backticks.
 */
export function wrap(selection: TextSelection, marker: '*' | '**'): TextSelection {
  const { text } = selection;
  const outside = outsideCode(selection);
  const { start } = outside;
  let { end } = outside;
  const selected = selectedWords({ text, start, end });
  if (selected.length === 0 && text.slice(start, end).trim() !== '') {
    return { text, start, end };
  }
  const ended = start === end ? endEmphasis(text, end, marker) : null;
  if (ended !== null) {
    return ended;
  }
  const ranges = selected.length > 0 ? selected : [{ start: end, end }];
  const whole = emphasised(text, ranges, marker);
  const removes = whole.unmarked.every((edges) => edges !== null);
  const { words, unmarked } =
    removes || selected.length === 0
      ? whole
      : emphasised(
          text,
          ranges.flatMap((range) => cutAtCrossings(text, range, marker)),
          marker,
        );
  let changed = '';
  let copied = 0;
  let newStart: number | null = null;
  for (const [index, range] of words.entries()) {
    const without = unmarked[index] ?? null;
    const kept = { ...range, open: '', words: text.slice(range.start, range.end), close: '' };
    const edges = without === null ? edgesWith(text, range, marker) : removes ? without : kept;
    changed += text.slice(copied, edges.start) + edges.open;
    newStart ??= changed.length;
    changed += edges.words;
    end = changed.length;
    changed += edges.close;
    copied = edges.end;
  }
  return { text: changed + text.slice(copied), start: newStart ?? start, end };
}

/** Moves a caret inside inline code to just after it; Markdown would show asterisks put there as they are. */
function outsideCode({ text, start, end }: TextSelection): Range {
  const code =
    start === end
      ? marksOf(text).code.find((span) => span.start < end && end < span.end)
      : undefined;
  return code === undefined ? { start, end } : { start: code.end, end: code.end };
}

/** The words of each range with the asterisks around them, and how each would lose the marker, or null if it has none. */
function emphasised(text: string, ranges: readonly Range[], marker: '*' | '**') {
  const words = ranges.map((range) => withEmphasis(text, range, marker));
  return { words, unmarked: words.map((range) => edgesWithout(text, range, marker)) };
}

/**
 * Takes the marker away beside the words, or ends the longer phrase before them and starts it again after them, with
 * spaces and punctuation outside both parts; null when the words have no such marker.
 */
function edgesWithout(text: string, range: EmphasisedWords, marker: '*' | '**'): Edges | null {
  const size = marker.length;
  if (hasMarker(range.asterisks, marker)) {
    const words = text.slice(range.start, range.end);
    return { start: range.start - size, open: '', words, close: '', end: range.end + size };
  }
  const around = markersAround(text, range, marker);
  const { before, inside, after, outer } = around;
  if (!isWhollyMarked(text, around)) {
    return null;
  }
  const { start, end } = around.words;
  const opening = before.length % 2 === 1 ? before.at(-1) : undefined;
  const closing = after.length % 2 === 1 ? after[0] : undefined;
  const first = opening === undefined ? '' : text.slice(opening.end, outer.start);
  const second = closing === undefined ? '' : text.slice(outer.end, closing.start);
  const opens = [...first.matchAll(asteriskRuns)];
  const closes = [...second.matchAll(asteriskRuns)];
  const isNested = opens.length % 2 === 1 && closes.length % 2 === 1;
  const [beforeInner, innerOpen, inBefore] = splitAround(
    first,
    isNested ? opens.at(-1) : undefined,
  );
  const [inAfter, innerClose, afterInner] = splitAround(second, isNested ? closes[0] : undefined);
  return {
    start: opening === undefined ? outer.start : opening.end - size,
    open:
      markedUpToWords(beforeInner, marker) +
      innerOpen +
      markedUpToWords(inBefore, marker) +
      text.slice(outer.start, start),
    words: withoutMarkers(text, around.words, inside, marker),
    close:
      text.slice(end, outer.end) +
      markedFromWords(inAfter, marker) +
      innerClose +
      markedFromWords(afterInner, marker),
    end: closing === undefined ? outer.end : closing.start + size,
  };
}

/** Whether phrases with this marker hold every letter, digit, picture and code of the words; a caret must be in one. */
function isWhollyMarked(text: string, { before, inside, words }: MarkersAround): boolean {
  let isMarked = before.length % 2 === 1;
  if (inside.length === 0) {
    return isMarked;
  }
  let start = words.start;
  for (const run of [...inside, { start: words.end, end: words.end }]) {
    const hasWords = partsOf(text.slice(start, run.start)).some(
      (part) => text[start + part.start] !== '*',
    );
    if (hasWords && !isMarked) {
      return false;
    }
    isMarked = !isMarked;
    start = run.end;
  }
  return true;
}

/** The text before the asterisks of other emphasis that goes on around the selected words, those, and the text after. */
function splitAround(text: string, run: RegExpExecArray | undefined): [string, string, string] {
  if (run === undefined) {
    return [text, '', ''];
  }
  return [text.slice(0, run.index), run[0], text.slice(run.index + run[0].length)];
}

function markedUpToWords(text: string, marker: string): string {
  const last = partsOf(text).at(-1);
  return last === undefined
    ? text
    : marker + text.slice(0, last.end) + marker + text.slice(last.end);
}

function markedFromWords(text: string, marker: string): string {
  const first = partsOf(text)[0];
  return first === undefined
    ? text
    : text.slice(0, first.start) + marker + text.slice(first.start) + marker;
}

/**
 * Puts the marker beside the words, or moves the one of a phrase next to them so that they become part of it. Marks of
 * the same kind among the words go, so that a later press finds only one pair around each phrase.
 */
function edgesWith(text: string, range: EmphasisedWords, marker: '*' | '**'): Edges {
  const { before, inside, after, outer, words } = markersAround(text, range, marker);
  const { start, end } = words;
  const closing = before.at(-1);
  const opening = after[0];
  const startsInPhrase = before.length % 2 === 1;
  const endsInPhrase = after.length % 2 === 1;
  const joinsBefore =
    !startsInPhrase &&
    closing !== undefined &&
    lengthOf(closing) === lengthOf(before.at(-2)) &&
    partsOf(text.slice(closing.end, outer.start)).length === 0;
  const joinsAfter =
    !endsInPhrase &&
    opening !== undefined &&
    lengthOf(opening) === lengthOf(after[1]) &&
    partsOf(text.slice(outer.end, opening.start)).length === 0;
  return {
    start: joinsBefore ? closing.end - marker.length : start,
    open: joinsBefore ? text.slice(closing.end, start) : startsInPhrase ? '' : marker,
    words: withoutMarkers(text, words, inside, marker),
    close: joinsAfter ? text.slice(end, opening.start) : endsInPhrase ? '' : marker,
    end: joinsAfter ? opening.start + marker.length : end,
  };
}

function withoutMarkers(
  text: string,
  { start, end }: Range,
  runs: readonly Range[],
  marker: '*' | '**',
): string {
  let kept = '';
  let copied = start;
  for (const run of runs) {
    kept += text.slice(copied, run.end - marker.length);
    copied = run.end;
  }
  return kept + text.slice(copied, end);
}

/** The asterisks that start and end phrases with this marker on the line of some words. */
interface MarkersAround {
  readonly before: readonly Range[];
  readonly inside: readonly Range[];
  readonly after: readonly Range[];
  /** The words, with all of the asterisks that they start or end in. */
  readonly words: Range;
  /** The words with the asterisks of the other kind of emphasis beside them. */
  readonly outer: Range;
}

function markersAround(text: string, range: EmphasisedWords, marker: '*' | '**'): MarkersAround {
  const runs = pairsOnLine(text, range, marker)
    .flat()
    .sort((one, other) => one.start - other.start);
  const isInside = (run: Range) => run.end > range.start && run.start < range.end;
  const isMarker = (run: Range) => hasMarker(lengthOf(run), marker);
  const inside = runs.filter(isInside);
  const words = {
    start: Math.min(range.start, inside[0]?.start ?? range.start),
    end: Math.max(range.end, inside.at(-1)?.end ?? range.end),
  };
  const outer = {
    start: Math.min(words.start, range.start - range.asterisks),
    end: Math.max(words.end, range.end + range.asterisks),
  };
  return {
    before: runs
      .filter((run) => !isInside(run) && run.start < outer.start)
      .map((run) => ({ start: run.start, end: Math.min(run.end, outer.start) }))
      .filter(isMarker),
    inside,
    after: runs
      .filter((run) => !isInside(run) && run.end > outer.end)
      .map((run) => ({ start: Math.max(run.start, outer.end), end: run.end }))
      .filter(isMarker),
    words,
    outer,
  };
}

/**
 * The asterisks that open and close phrases with this marker on a line, as the Markdown parser reads them; others, as in
 * `2 * 3`, are text. Each is the whole run of asterisks its marks stand in, so `***` serves both kinds.
 */
function pairsOnLine(
  text: string,
  range: Range,
  marker: '*' | '**',
): readonly (readonly [Range, Range])[] {
  const lineStart = startOfLine(text, range.start);
  const nextLine = text.indexOf('\n', range.end);
  const lineEnd = nextLine < 0 ? text.length : nextLine;
  return marksOf(text)
    .phrases.filter(
      (phrase) =>
        phrase.marker === marker && phrase.open.start >= lineStart && phrase.close.end <= lineEnd,
    )
    .map((phrase) => [asteriskRun(text, phrase.open), asteriskRun(text, phrase.close)] as const);
}

function asteriskRun(text: string, { start, end }: Range): Range {
  let runStart = start;
  while (text[runStart - 1] === '*' && text[runStart - 2] !== '\\') {
    runStart -= 1;
  }
  let runEnd = end;
  while (text[runEnd] === '*') {
    runEnd += 1;
  }
  return { start: runStart, end: runEnd };
}

/**
 * Cuts the selected words of a line at the asterisks of phrases of the other kind that start inside them and end
 * outside, or the other way round, so that the new marks nest inside or around those phrases instead of crossing them.
 */
function cutAtCrossings(text: string, range: Range, marker: '*' | '**'): readonly Range[] {
  const other = marker === '*' ? '**' : '*';
  const cuts = marksOf(text)
    .phrases.filter((phrase) => phrase.marker === other)
    .flatMap(({ open, close }) => {
      const opensInside = open.start >= range.start && open.end <= range.end;
      const closesInside = close.start >= range.start && close.end <= range.end;
      if (opensInside === closesInside) {
        return [];
      }
      return [asteriskRun(text, opensInside ? open : close)];
    })
    .sort((one, another) => one.start - another.start);
  const pieces: Range[] = [];
  let start = range.start;
  for (const cut of [...cuts, { start: range.end, end: range.end }]) {
    const piece = text.slice(start, cut.start);
    if (partsOf(piece).some((part) => piece[part.start] !== '*')) {
      const wordsStart = start + piece.length - piece.trimStart().length;
      pieces.push({ start: wordsStart, end: wordsStart + piece.trim().length });
    }
    start = Math.max(start, cut.end);
  }
  return pieces;
}

function lengthOf(range: Range | undefined): number {
  return range === undefined ? 0 : range.end - range.start;
}

function partsOf(text: string): readonly Range[] {
  return [...text.matchAll(phraseParts)]
    .filter(([part]) => !part.startsWith('\\'))
    .map((part) => ({ start: part.index, end: part.index + part[0].length }));
}

/** Takes a caret at the end of emphasised words past their closing marker, with the spaces typed after them. */
function endEmphasis(text: string, caret: number, marker: '*' | '**'): TextSelection | null {
  const line = text.slice(startOfLine(text, caret), caret);
  const typed = line.slice(lineMarkers.exec(line)?.[0].length ?? 0);
  const words = typed.trimEnd();
  const runs = words.match(/\*+/g) ?? [];
  const isOpen = runs.filter((run) => hasMarker(run.length, marker)).length % 2 === 1;
  const isEmpty = hasMarker(asterisksAtEnd(words), marker);
  if (!isOpen || isEmpty || !hasMarker(asterisksAtStart(text.slice(caret)), marker)) {
    return null;
  }
  const spaces = typed.slice(words.length);
  const before = text.slice(0, caret - spaces.length) + marker + spaces;
  const end = before.length;
  return { text: before + text.slice(caret + marker.length), start: end, end };
}

function hasMarker(asterisks: number, marker: '*' | '**'): boolean {
  return marker === '*' ? asterisks % 2 === 1 : asterisks >= 2;
}

/** The words without the asterisks around them, which may be inside the selection, outside it, or on both sides. */
function withEmphasis(text: string, range: Range, marker: '*' | '**'): EmphasisedWords {
  const selected = text.slice(range.start, range.end);
  const start = range.start + asterisksAtStart(selected);
  const end = range.end - asterisksAtEnd(selected);
  const isPairAround = (kind: '*' | '**') =>
    pairsOnLine(text, range, kind).some(
      ([opening, closing]) => opening.end === start && closing.start === end,
    ) || isAroundLoneMarker(text, { start, end }, kind);
  if (start < end && isPairAround(marker)) {
    return { start, end, asterisks: asterisksAround(text, { start, end }) };
  }
  const words = start < end && isPairAround(marker === '*' ? '**' : '*') ? { start, end } : range;
  const asterisks = asterisksAround(text, words);
  const italic = asterisks % 2;
  return {
    ...words,
    asterisks: range.start === range.end ? asterisks : marker === '*' ? asterisks - italic : italic,
  };
}

/** Whether the words have the marker on both sides and one as text among them, as in `*2*50 credits*`. */
function isAroundLoneMarker(text: string, words: Range, marker: '*' | '**'): boolean {
  const runs = [...text.slice(words.start, words.end).matchAll(asteriskRuns)];
  return (
    hasMarker(asterisksAround(text, words), marker) &&
    runs.filter((run) => hasMarker(run[0].length, marker)).length % 2 === 1
  );
}

function asterisksAround(text: string, { start, end }: Range): number {
  return Math.min(asterisksAtEnd(text.slice(0, start)), asterisksAtStart(text.slice(end)));
}

function startOfLine(text: string, position: number): number {
  return position === 0 ? 0 : text.lastIndexOf('\n', position - 1) + 1;
}

function asterisksAtStart(text: string): number {
  let count = 0;
  while (text[count] === '*') {
    count += 1;
  }
  return count;
}

function asterisksAtEnd(text: string): number {
  let count = 0;
  while (text[text.length - 1 - count] === '*') {
    count += 1;
  }
  return count;
}

/** The selected words of every line that can be emphasised, without the spaces around them. */
function selectedWords(selection: TextSelection): readonly Range[] {
  return joinedWhereOverlapping(selectedWordsOfEachLine(selection));
}

/** Joins ranges that overlap, as two lines do when inline code runs from one into the next. */
function joinedWhereOverlapping(ranges: readonly Range[]): readonly Range[] {
  const joined: Range[] = [];
  for (const range of ranges) {
    const previous = joined.at(-1);
    if (previous !== undefined && range.start < previous.end) {
      joined[joined.length - 1] = { start: previous.start, end: Math.max(previous.end, range.end) };
    } else {
      joined.push(range);
    }
  }
  return joined;
}

function selectedWordsOfEachLine({ text, start, end }: TextSelection): readonly Range[] {
  return wordLines(text).flatMap((line) => {
    if (isOnlyPicture(text, line)) {
      return [];
    }
    const from = Math.max(start, line.start);
    const selected = text.slice(from, Math.max(from, Math.min(end, line.end)));
    const words = selected.trim();
    const wordsStart = from + selected.length - selected.trimStart().length;
    return words === ''
      ? []
      : [withWholeCode(text, { start: wordsStart, end: wordsStart + words.length })];
  });
}

/** Widens the words to take in all of any inline code they start or end inside. */
function withWholeCode(text: string, words: Range): Range {
  const { code } = marksOf(text);
  const first = code.find((span) => span.start < words.start && words.start < span.end);
  const last = code.find((span) => span.start < words.end && words.end < span.end);
  return { start: first?.start ?? words.start, end: last?.end ?? words.end };
}

function isOnlyPicture(text: string, line: Range): boolean {
  const words = text.slice(line.start, line.end);
  const start = line.start + words.length - words.trimStart().length;
  const end = start + words.trim().length;
  return marksOf(text).pictures.some((picture) => picture.start === start && picture.end === end);
}

/** The lines without their markers, leaving out dividers, code blocks and the underlines of headings. */
function wordLines(text: string): readonly Range[] {
  const { untouchable } = marksOf(text);
  const lines: Range[] = [];
  let lineStart = 0;
  for (const line of text.split('\n')) {
    const markers = lineMarkers.exec(line)?.[0].length ?? 0;
    const wordsStart = lineStart + markers;
    if (!untouchable.some((block) => block.start <= wordsStart && wordsStart < block.end)) {
      lines.push({ start: wordsStart, end: lineStart + line.length });
    }
    lineStart += line.length + 1;
  }
  return lines;
}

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
    const markersStart = line.start + line.quotes + (line.markers === '' ? 0 : line.indent);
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

/** The same text for every bullet and for every number, so `* ` counts as the `- ` of the bulleted list button. */
function markerKind(markers: string): string {
  const first = markers.slice(0, markers.indexOf(' ') + 1);
  return first.replace(/^\d+[.)]/, '1.').replace(/^[*+]/, '-');
}
