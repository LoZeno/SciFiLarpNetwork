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
const divider = /^(?:[-*_=] *){3,}$/;
const onlyPicture = /^!\[[^\]]*\](?:\([^)]*\)|\[[^\]]*\])$/;
const codeFence = /^(?:`{3}(?=`*[^`]*$)|~{3})/;

/** Words and the number of asterisks on each side of them: 1 is italic, 2 is bold, 3 is both. */
interface EmphasisedWords extends Range {
  readonly asterisks: number;
}

/**
 * Puts `marker` on both sides of the selected words, `**` for bold or `*` for italic, or takes it away when all of them
 * have it; with nothing but spaces selected the caret ends up between the two markers, ready for typing, and pressed
 * again after the typed words it goes past the second one. Markdown reads no emphasis around outer spaces, across
 * paragraphs or around a list marker, so each line is marked by itself and those stay outside. Pictures, dividers and
 * code blocks stay as they are.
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
  const removes = words.every(({ asterisks }) => hasMarker(asterisks, marker));
  let changed = '';
  let copied = 0;
  let newStart: number | null = null;
  for (const range of words) {
    const isKept = !removes && hasMarker(range.asterisks, marker);
    const added = removes || isKept ? '' : marker;
    const removed = removes ? marker.length : 0;
    changed += text.slice(copied, range.start - removed) + added;
    newStart ??= changed.length;
    changed += text.slice(range.start, range.end);
    end = changed.length;
    changed += added;
    copied = range.end + removed;
  }
  return { text: changed + text.slice(copied), start: newStart ?? start, end };
}

/** Takes a caret at the end of emphasised words past their closing marker, with the spaces typed after them. */
function endEmphasis(text: string, caret: number, marker: '*' | '**'): TextSelection | null {
  const lineStart = caret === 0 ? 0 : text.lastIndexOf('\n', caret - 1) + 1;
  const line = text.slice(lineStart, caret);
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

/** Whether the asterisks around `core` belong together, unlike those of `**one** and **two**`. */
function isOnePair(core: string): boolean {
  const next = core.indexOf('*');
  return next < 0 || core.charAt(next - 1).trim() === '';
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
  const firstLine = start === 0 ? 0 : text.lastIndexOf('\n', start - 1) + 1;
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
  const start = end === 0 ? 0 : text.lastIndexOf('\n', end - 1) + 1;
  const [, indent = '', markers = ''] = listMarkers.exec(text.slice(start, end)) ?? [];
  return { start, end, indent: indent.length, markers };
}

/** The same text for every bullet and for every number, so `* ` counts as the `- ` of the bulleted list button. */
function markerKind(markers: string): string {
  const first = markers.slice(0, markers.indexOf(' ') + 1);
  return first.replace(/^\d+[.)]/, '1.').replace(/^[*+]/, '-');
}
