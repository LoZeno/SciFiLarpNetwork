import {
  contentOf,
  firstUnitFrom,
  withCaret,
  written,
  type Content,
  type Marker,
  type Unit,
} from './content';
import { lengthOfLineMarkers, startOfLine, wordLines } from './lines';
import { marksOf, type Range } from './markdownTree';
import type { TextSelection } from './textSelection';

type Units = readonly Unit[];
type Spans = readonly Range[];

/**
 * Puts `marker` on both sides of the selected words, `**` for bold or `*` for italic, or takes it away when all of them
 * have it, also when the marked phrase is longer; words beside a marked phrase join it. With nothing but spaces selected
 * the caret ends up between two markers, ready for typing, and pressed again after the typed words it goes past the
 * second one. Markdown reads no emphasis around outer spaces, across paragraphs or around a list marker, so each line is
 * marked by itself and those stay outside. A picture alone on its line, dividers and code blocks stay as they are;
 * inline code and a picture beside words are marked whole. When Markdown cannot show the change, the text stays as it is.
 */
export function wrap(selection: TextSelection, marker: Marker): TextSelection {
  return selection.text.slice(selection.start, selection.end).trim() === ''
    ? wrapCaret(selection, marker)
    : wrapWords(selection, marker);
}

function wrapWords(selection: TextSelection, marker: Marker): TextSelection {
  const content = contentOf(selection.text);
  const { units, spans } = content;
  const lines = selectedLines(selection, units);
  const [first, last] = [lines[0], lines.at(-1)];
  if (first === undefined || last === undefined) {
    return selection;
  }
  const others = spans[otherMarker(marker)];
  const before = coverage(units, spans[marker]);
  const removes = isWhollyCovered(units, lines, before);
  const intended = before.slice();
  for (const line of lines) {
    intended.fill(removes ? 0 : 1, line.start, line.end);
  }
  const changed = lines.reduce<Spans>(
    (current, line) => (removes ? without(units, current, line) : joined(units, current, line)),
    spans[marker],
  );
  const plans = [
    spansWith(marker, cutWhereCrossing(units, changed, others), others),
    spansWith(marker, tidied(units, changed), cutWhereCrossing(units, others, changed)),
  ];
  for (const plan of plans) {
    const after = coverage(units, plan[marker]);
    const selected = removes ? { start: first.start, end: last.end } : covered(lines, after);
    if (selected !== null && hasStyles(units, after, intended)) {
      const planned = { ...content, spans: plan };
      const result = written(planned, selected);
      if (isReadAs(result.text, planned)) {
        return result;
      }
    }
  }
  return selection;
}

function wrapCaret(selection: TextSelection, marker: Marker): TextSelection {
  const { text } = selection;
  const { atoms, untouchable } = marksOf(text);
  const atom = atoms.find(({ start, end }) => start < selection.end && selection.end < end);
  const caret = atom?.end ?? selection.end;
  const block = untouchable.find(({ start, end }) => start <= caret && caret <= end);
  // The empty markers of an earlier press, alone on their line, read as a divider.
  if (block !== undefined && !/^\*+$/.test(text.slice(block.start, block.end))) {
    return selection;
  }
  const ended = selection.start === selection.end ? endEmphasis(text, caret, marker) : null;
  if (ended !== null) {
    return ended;
  }
  const size = marker.length;
  const asterisks = Math.min(
    asterisksAtEnd(text.slice(0, caret)),
    asterisksAtStart(text.slice(caret)),
  );
  if (hasMarker(asterisks, marker)) {
    const start = caret - size;
    return { text: text.slice(0, start) + text.slice(caret + size), start, end: start };
  }
  if (block !== undefined && asterisks === 0) {
    return selection;
  }
  const { index, content } = withCaret(text, contentOf(text), caret);
  const { units, spans } = content;
  const others = spans[otherMarker(marker)];
  const position = { start: index, end: index + 1 };
  const isInside = spans[marker].some(({ start, end }) => start <= index && index < end);
  const changed = isInside
    ? without(units, spans[marker], position)
    : cutWhereCrossing(units, joined(units, spans[marker], position), others);
  return written({ ...content, spans: spansWith(marker, changed, others) }, position);
}

function otherMarker(marker: Marker): Marker {
  return marker === '*' ? '**' : '*';
}

function spansWith(marker: Marker, spans: Spans, others: Spans): Content['spans'] {
  return marker === '*' ? { '*': spans, '**': others } : { '*': others, '**': spans };
}

/** The selected units of every line that can be emphasised, without the spaces around them. */
function selectedLines({ text, start, end }: TextSelection, units: Units): Spans {
  return wordLines(text).flatMap((line) => {
    const whole = withoutSpaces(units, unitsOf(units, line));
    if (whole.end - whole.start === 1 && units[whole.start]?.kind === 'picture') {
      return [];
    }
    const from = Math.max(start, line.start);
    const to = Math.min(end, line.end);
    const words = withoutSpaces(units, unitsOf(units, { start: from, end: to }));
    return from < to && words.start < words.end ? [words] : [];
  });
}

/** The units that a range of the text touches, so all of a unit that it starts or ends inside. */
function unitsOf(units: Units, { start, end }: Range): Range {
  return { start: firstUnitEndingAfter(units, start), end: firstUnitFrom(units, end) };
}

function firstUnitEndingAfter(units: Units, position: number): number {
  const next = firstUnitFrom(units, position);
  const previous = units[next - 1];
  const isInside =
    units[next]?.source !== position &&
    previous !== undefined &&
    position < previous.source + previous.length;
  return isInside ? next - 1 : next;
}

function withoutSpaces(units: Units, range: Range): Range {
  let { start, end } = range;
  while (start < end && units[start]?.edge === 'space') {
    start += 1;
  }
  while (start < end && units[end - 1]?.edge === 'space') {
    end -= 1;
  }
  return { start, end };
}

/** For each unit 1 when a span holds it, otherwise 0. */
function coverage(units: Units, spans: Spans): Uint8Array {
  const held = new Uint8Array(units.length);
  for (const { start, end } of spans) {
    held.fill(1, start, end);
  }
  return held;
}

/** Whether every selected word and symbol is held, or every character when there are none. */
function isWhollyCovered(units: Units, lines: Spans, held: Uint8Array): boolean {
  const selected = lines.flatMap(({ start, end }) =>
    Array.from({ length: end - start }, (_, offset) => start + offset),
  );
  const solid = selected.filter((index) => isSolid(units[index]));
  return (solid.length > 0 ? solid : selected).every((index) => held[index] === 1);
}

/** Whether a unit is something a phrase starts or ends with; spaces and punctuation at its ends stay outside. */
function isSolid(unit: Unit | undefined): boolean {
  return unit?.kind === 'word' || unit?.kind === 'symbol' || unit?.kind === 'picture';
}

/** Adds the units as a phrase, or as part of the phrases they touch or have only spaces and punctuation in between. */
function joined(units: Units, spans: Spans, added: Range): Spans {
  const isBeside = (from: number, to: number) => {
    for (let index = from; index < to; index += 1) {
      if (isSolid(units[index]) || units[index]?.kind === 'newline') {
        return false;
      }
    }
    return true;
  };
  const beside = spans.filter(
    (span) => isBeside(span.end, added.start) && isBeside(added.end, span.start),
  );
  const whole = {
    start: Math.min(added.start, ...beside.map((span) => span.start)),
    end: Math.max(added.end, ...beside.map((span) => span.end)),
  };
  return [...spans.filter((span) => span.end <= whole.start || span.start >= whole.end), whole];
}

/** Ends each phrase that holds some of the units before them, and starts it again after them. */
function without(units: Units, spans: Spans, removed: Range): Spans {
  return spans.flatMap((span) => {
    if (span.end <= removed.start || span.start >= removed.end) {
      return [span];
    }
    let end = removed.start;
    while (end > span.start && !isSolid(units[end - 1])) {
      end -= 1;
    }
    let start = removed.end;
    while (start < span.end && !isSolid(units[start])) {
      start += 1;
    }
    return [
      { start: span.start, end },
      { start, end: span.end },
    ].filter((part) => part.start < part.end);
  });
}

/** Cuts phrases where phrases of the other kind start or end across them, so that marks nest and never cross. */
function cutWhereCrossing(units: Units, spans: Spans, others: Spans): Spans {
  const pieces = spans.flatMap((span) => {
    const cuts = others.flatMap((other) => {
      if (span.start < other.start && other.start < span.end && span.end < other.end) {
        return [other.start];
      }
      return other.start < span.start && span.start < other.end && other.end < span.end
        ? [other.end]
        : [];
    });
    const edges = [span.start, ...cuts.sort((one, another) => one - another), span.end];
    return edges.slice(1).map((end, index) => ({ start: edges[index] ?? end, end }));
  });
  return tidied(units, pieces);
}

/** Moves the ends of phrases inwards to where Markdown reads asterisks as marks; what is left empty goes. */
function tidied(units: Units, spans: Spans): Spans {
  return spans
    .map((span) => {
      let { start, end } = span;
      while (start < end && !canMark(units[start], units[start - 1])) {
        start += 1;
      }
      while (start < end && !canMark(units[end - 1], units[end])) {
        end -= 1;
      }
      return { start, end };
    })
    .filter(({ start, end }) => start < end);
}

/** Whether asterisks between a unit inside a phrase and its neighbour outside can open or close the phrase. */
function canMark(inside: Unit | undefined, outside: Unit | undefined): boolean {
  return (
    inside?.edge === 'caret' ||
    inside?.edge === 'letter' ||
    (inside?.edge === 'punctuation' && outside?.edge !== 'letter')
  );
}

/** From the first to the last selected unit that has the style, or null when none has it. */
function covered(lines: Spans, held: Uint8Array): Range | null {
  const [first, last] = [lines[0], lines.at(-1)];
  if (first === undefined || last === undefined) {
    return null;
  }
  let { start } = first;
  let { end } = last;
  while (start < end && held[start] !== 1) {
    start += 1;
  }
  while (start < end && held[end - 1] !== 1) {
    end -= 1;
  }
  return start < end ? { start, end } : null;
}

/** Whether every word and picture has the style it should; punctuation and symbols may have to stay without. */
function hasStyles(units: Units, held: Uint8Array, intended: Uint8Array): boolean {
  return units.every(
    ({ kind }, index) => (kind !== 'word' && kind !== 'picture') || held[index] === intended[index],
  );
}

/** Whether the Markdown parser reads the text as this content, with the same phrases and nothing else changed. */
function isReadAs(text: string, { text: words, units, spans, structure }: Content): boolean {
  const read = contentOf(text);
  return (
    read.text === words &&
    read.structure === structure &&
    (['*', '**'] as const).every((marker) => {
      const expected = coverage(units, spans[marker]);
      return coverage(read.units, read.spans[marker]).every(
        (held, index) => held === expected[index],
      );
    })
  );
}

/** Takes a caret at the end of emphasised words past their closing marker, with the spaces typed after them. */
function endEmphasis(text: string, caret: number, marker: Marker): TextSelection | null {
  const line = text.slice(startOfLine(text, caret), caret);
  const typed = line.slice(lengthOfLineMarkers(line));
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

/** Whether asterisks that stand together hold the marker: 1 is italic, 2 is bold, 3 is both. */
function hasMarker(asterisks: number, marker: Marker): boolean {
  return marker === '*' ? asterisks % 2 === 1 : asterisks >= 2;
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
