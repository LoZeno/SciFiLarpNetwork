/** A text and its selection, before or after a toolbar change. */
export interface TextSelection {
  readonly text: string;
  readonly start: number;
  readonly end: number;
}

type Range = Omit<TextSelection, 'text'>;

/** The list, quote and heading markers at the start of a line. */
const lineMarkers = /^\s*(?:(?:[-*+>]|#{1,6}|\d{1,9}[.)]) )*/;
/** The spaces before a line's list and heading markers, and those markers; a number after another marker is text. */
const listMarkers = /^(\s*)((?:(?:[-*+]|#{1,6}|\d{1,9}[.)]) (?:(?:[-*+]|#{1,6}) )*)?)/;
const letterOrDigit = /[\p{L}\p{N}]/u;
/** The asterisks that stand together, without those written as text with a backslash. */
const asteriskRuns = /(?<![\\*])\*+/g;
/** What a phrase can start or end with: letters, digits, pictures, code and other markers, or text after a backslash. */
const phraseParts = /\\[^\p{L}\p{N}]|!\[[^\]]*\](?:\([^)]*\)|\[[^\]]*\])|[\p{L}\p{N}*`]/gu;
const divider = /^(?:[-*_=] *){3,}$/;
const onlyPicture = /^!\[[^\]]*\](?:\([^)]*\)|\[[^\]]*\])$/;
const codeFence = /^(?:`{3}(?=`*[^`]*$)|~{3})/;

/** Words and the number of asterisks on each side of them: 1 is italic, 2 is bold, 3 is both. */
interface EmphasisedWords extends Range {
  readonly asterisks: number;
}

/** New text around some words: `open` from `start` up to them, and `close` after them up to `end`. */
interface Edges extends Range {
  readonly open: string;
  readonly close: string;
}

/**
 * Puts `marker` on both sides of the selected words, `**` for bold or `*` for italic, or takes it away when all of them
 * have it, also when the marked phrase is longer; words beside a marked phrase join it. With nothing but spaces selected
 * the caret ends up between the two markers, ready for typing, and pressed again after the typed words it goes past the
 * second one. Markdown reads no emphasis around outer spaces, across paragraphs or around a list marker, so each line is
 * marked by itself and those stay outside. Pictures, dividers and code blocks stay as they are.
 */
export function wrap({ text, start, end }: TextSelection, marker: '*' | '**'): TextSelection {
  const selected = selectedWords({ text, start, end });
  if (selected.length === 0 && text.slice(start, end).trim() !== '') {
    return { text, start, end };
  }
  const ended = start === end ? endEmphasis(text, end, marker) : null;
  if (ended !== null) {
    return ended;
  }
  const ranges = selected.length > 0 ? selected : [{ start: end, end }];
  const words = ranges.map((range) => withEmphasis(text, range));
  const unmarked = words.map((range) => edgesWithout(text, range, marker));
  const removes = unmarked.every((edges) => edges !== null);
  let changed = '';
  let copied = 0;
  let newStart: number | null = null;
  for (const [index, range] of words.entries()) {
    const without = unmarked[index] ?? null;
    const kept = { ...range, open: '', close: '' };
    const edges = without === null ? edgesWith(text, range, marker) : removes ? without : kept;
    changed += text.slice(copied, edges.start) + edges.open;
    newStart ??= changed.length;
    changed += text.slice(range.start, range.end);
    end = changed.length;
    changed += edges.close;
    copied = edges.end;
  }
  return { text: changed + text.slice(copied), start: newStart ?? start, end };
}

/**
 * Takes the marker away beside the words, or ends the longer phrase before them and starts it again after them, with
 * spaces and punctuation outside both parts; null when the words have no such marker.
 */
function edgesWithout(text: string, range: EmphasisedWords, marker: '*' | '**'): Edges | null {
  const size = marker.length;
  if (hasMarker(range.asterisks, marker)) {
    return { start: range.start - size, open: '', close: '', end: range.end + size };
  }
  const { before, after, outer, isCrossed } = markersAround(text, range, marker);
  const opening = before.at(-1);
  const closing = after[0];
  if (
    isCrossed ||
    opening === undefined ||
    closing === undefined ||
    before.length % 2 === 0 ||
    after.length % 2 === 0 ||
    text.charAt(opening.end).trim() === '' ||
    text.charAt(closing.start - 1).trim() === ''
  ) {
    return null;
  }
  const first = text.slice(opening.end, outer.start);
  const second = text.slice(outer.end, closing.start);
  const opens = [...first.matchAll(asteriskRuns)];
  const closes = [...second.matchAll(asteriskRuns)];
  const isNested = opens.length % 2 === 1 && closes.length % 2 === 1;
  const [beforeInner, innerOpen, inBefore] = splitAround(
    first,
    isNested ? opens.at(-1) : undefined,
  );
  const [inAfter, innerClose, afterInner] = splitAround(second, isNested ? closes[0] : undefined);
  return {
    start: opening.end - size,
    open:
      markedUpToWords(beforeInner, marker) +
      innerOpen +
      markedUpToWords(inBefore, marker) +
      text.slice(outer.start, range.start),
    close:
      text.slice(range.end, outer.end) +
      markedFromWords(inAfter, marker) +
      innerClose +
      markedFromWords(afterInner, marker),
    end: closing.start + size,
  };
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

/** Puts the marker beside the words, or moves the one of a phrase next to them so that they become part of it. */
function edgesWith(text: string, range: EmphasisedWords, marker: '*' | '**'): Edges {
  const { before, after, outer, isCrossed } = markersAround(text, range, marker);
  const closing = before.at(-1);
  const opening = after[0];
  const joinsBefore =
    !isCrossed &&
    closing !== undefined &&
    before.length % 2 === 0 &&
    lengthOf(closing) === lengthOf(before.at(-2)) &&
    text.charAt(closing.start - 1).trim() !== '' &&
    partsOf(text.slice(closing.end, outer.start)).length === 0;
  const joinsAfter =
    !isCrossed &&
    opening !== undefined &&
    after.length % 2 === 0 &&
    lengthOf(opening) === lengthOf(after[1]) &&
    text.charAt(opening.end).trim() !== '' &&
    partsOf(text.slice(outer.end, opening.start)).length === 0;
  return {
    start: joinsBefore ? closing.end - marker.length : range.start,
    open: joinsBefore ? text.slice(closing.end, range.start) : marker,
    close: joinsAfter ? text.slice(range.end, opening.start) : marker,
    end: joinsAfter ? opening.start + marker.length : range.end,
  };
}

/** The asterisks with this marker on the line of some words. */
interface MarkersAround {
  readonly before: readonly Range[];
  readonly after: readonly Range[];
  /** The words with the asterisks of the other kind of emphasis beside them. */
  readonly outer: Range;
  /** Whether there are also some inside the words. */
  readonly isCrossed: boolean;
}

function markersAround(text: string, range: EmphasisedWords, marker: '*' | '**'): MarkersAround {
  const outer = { start: range.start - range.asterisks, end: range.end + range.asterisks };
  const lineStart = startOfLine(text, range.start);
  const nextLine = text.indexOf('\n', range.end);
  const line = text.slice(lineStart, nextLine < 0 ? text.length : nextLine);
  const wordsStart = lineStart + (lineMarkers.exec(line)?.[0].length ?? 0);
  const runs = [...text.slice(wordsStart, lineStart + line.length).matchAll(asteriskRuns)].map(
    (run) => ({ start: wordsStart + run.index, end: wordsStart + run.index + run[0].length }),
  );
  const isMarker = (run: Range) => hasMarker(lengthOf(run), marker);
  return {
    before: runs
      .filter((run) => run.start < outer.start)
      .map((run) => ({ start: run.start, end: Math.min(run.end, outer.start) }))
      .filter(isMarker),
    after: runs
      .filter((run) => run.end > outer.end)
      .map((run) => ({ start: Math.max(run.start, outer.end), end: run.end }))
      .filter(isMarker),
    outer,
    isCrossed: runs.some((run) => run.end > range.start && run.start < range.end && isMarker(run)),
  };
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
function withEmphasis(text: string, { start, end }: Range): EmphasisedWords {
  const outside = Math.min(asterisksAtEnd(text.slice(0, start)), asterisksAtStart(text.slice(end)));
  const selected = text.slice(start, end);
  const coreStart = start + asterisksAtStart(selected);
  const coreEnd = end - asterisksAtEnd(selected);
  if (coreStart >= coreEnd || !isOnePair(text.slice(coreStart, coreEnd))) {
    const cutsTwoPairs = outside > 0 && start < end && coreStart === start && coreEnd === end;
    return cutsTwoPairs
      ? withEmphasis(text, { start: start - outside, end: end + outside })
      : { start, end, asterisks: outside };
  }
  return {
    start: coreStart,
    end: coreEnd,
    asterisks: Math.min(
      asterisksAtEnd(text.slice(0, coreStart)),
      asterisksAtStart(text.slice(coreEnd)),
    ),
  };
}

/**
 * Whether the asterisks around `core` belong together, unlike those of `**one** and **two**`: the first ones inside it
 * start another phrase, or stand alone between two letters or digits.
 */
function isOnePair(core: string): boolean {
  const [first, ...others] = core.matchAll(/\*+/g);
  if (first === undefined) {
    return true;
  }
  const before = core.charAt(first.index - 1);
  const isBeforeWord = letterOrDigit.test(core.charAt(first.index + first[0].length));
  return (
    before.trim() === '' ||
    (isBeforeWord && (!letterOrDigit.test(before) || others.length % 2 === 0))
  );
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
function selectedWords({ text, start, end }: TextSelection): readonly Range[] {
  return wordLines(text).flatMap((line) => {
    if (onlyPicture.test(text.slice(line.start, line.end).trim())) {
      return [];
    }
    const from = Math.max(start, line.start);
    const selected = text.slice(from, Math.max(from, Math.min(end, line.end)));
    const words = selected.trim();
    const wordsStart = from + selected.length - selected.trimStart().length;
    return words === '' ? [] : [{ start: wordsStart, end: wordsStart + words.length }];
  });
}

/** The lines without their markers, leaving out dividers and code blocks. */
function wordLines(text: string): readonly Range[] {
  const lines: Range[] = [];
  let openFence = '';
  let lineStart = 0;
  for (const line of text.split('\n')) {
    const markers = lineMarkers.exec(line)?.[0].length ?? 0;
    const fence = codeFence.exec(line.slice(markers).trim())?.[0] ?? '';
    if (openFence !== '') {
      openFence = fence === openFence ? '' : openFence;
    } else if (fence !== '') {
      openFence = fence;
    } else if (!divider.test(line.trim())) {
      lines.push({ start: lineStart + markers, end: lineStart + line.length });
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
    const markersStart = line.markers === '' ? line.start : line.start + line.indent;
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
  readonly indent: number;
  readonly markers: string;
}

function markedLine(text: string, end: number): MarkedLine {
  const start = startOfLine(text, end);
  const [, indent = '', markers = ''] = listMarkers.exec(text.slice(start, end)) ?? [];
  return { start, end, indent: indent.length, markers };
}

/** The same text for every bullet and for every number, so `* ` counts as the `- ` of the bulleted list button. */
function markerKind(markers: string): string {
  const first = markers.slice(0, markers.indexOf(' ') + 1);
  return first.replace(/^\d+[.)]/, '1.').replace(/^[*+]/, '-');
}
