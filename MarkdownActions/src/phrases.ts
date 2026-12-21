import type { Content, Marker, Spans, Unit, Units } from './content';
import type { Range } from './markdownTree';

/** For each unit 1 when a span holds it, otherwise 0. */
export function coverage(units: Units, spans: Spans): Uint8Array {
  const held = new Uint8Array(units.length);
  for (const { start, end } of spans) {
    held.fill(1, start, end);
  }
  return held;
}

/** Whether a unit is something a phrase starts or ends with; spaces and punctuation at its ends stay outside. */
export function isSolid(unit: Unit | undefined): boolean {
  return unit?.kind === 'word' || unit?.kind === 'symbol' || unit?.kind === 'picture';
}

/** Whether a phrase may end at the unit when another part of it goes: a solid one, or an end of a link. */
function isEnd(unit: Unit | undefined): boolean {
  return isSolid(unit) || unit?.kind === 'wrapper';
}

/**
 * How far a phrase reaches for others to join: those right beside it, those with only punctuation in between, the next one
 * on each side, or all in a row.
 */
export type Reach = 'adjacent' | 'touching' | 'next' | 'all';

/** Adds the units as a phrase, or as part of the phrases with only spaces and punctuation in between. */
export function joined(units: Units, spans: Spans, added: Range, reach: Reach = 'all'): Spans {
  const isBeside = (from: number, to: number) =>
    hasOnlyGaps(units, from, to) &&
    (reach !== 'adjacent' || from >= to) &&
    (reach !== 'touching' || units.slice(from, to).every(({ edge }) => edge !== 'space'));
  const beside = spans.filter(
    (span) => isBeside(span.end, added.start) && isBeside(added.end, span.start),
  );
  if (beside.length === 0) {
    return [...spans, added];
  }
  const whole = {
    start: Math.min(added.start, ...beside.map((span) => span.start)),
    end: Math.max(added.end, ...beside.map((span) => span.end)),
  };
  const others = spans.filter((span) => !beside.includes(span));
  return reach === 'next' ? [...others, whole] : joined(units, others, whole, reach);
}

/**
 * Adds each of the spans as `joined` does, in one pass from the first to the last, because looking at every phrase for
 * every line takes seconds on a long text.
 */
export function joinedWithAll(
  units: Units,
  spans: Spans,
  added: Spans,
  reach: 'all' | 'adjacent' = 'all',
): Spans {
  const ordered = [
    ...spans.map((span) => ({ span, isAdded: false })),
    ...added.map((span) => ({ span, isAdded: true })),
  ].sort((one, other) => one.span.start - other.span.start);
  const rows: { start: number; end: number; hasAdded: boolean; spans: Range[] }[] = [];
  for (const { span, isAdded } of ordered) {
    const row = rows.at(-1);
    const isBeside =
      row !== undefined &&
      (reach === 'all' ? hasOnlyGaps(units, row.end, span.start) : row.end >= span.start);
    if (isBeside) {
      row.end = Math.max(row.end, span.end);
      row.hasAdded ||= isAdded;
      row.spans.push(span);
    } else {
      rows.push({ ...span, hasAdded: isAdded, spans: [span] });
    }
  }
  return rows.flatMap(({ start, end, hasAdded, spans: apart }) =>
    hasAdded ? [{ start, end }] : apart,
  );
}

/** Whether there is nothing but spaces and punctuation of one line from one unit to another. */
function hasOnlyGaps(units: Units, from: number, to: number): boolean {
  for (let index = from; index < to; index += 1) {
    const unit = units[index];
    if (isSolid(unit) || unit?.kind === 'newline') {
      return false;
    }
  }
  return true;
}

/** Whether a unit is a symbol or a punctuation mark that belongs to the word it touches. */
function isLoose(unit: Unit | undefined): boolean {
  return unit?.edge === 'punctuation' && (unit.kind === 'symbol' || unit.kind === 'filler');
}

/**
 * Takes units out of the phrases that hold them, with the symbols and punctuation that touch them, as Markdown reads no
 * marks between those and a word.
 */
export function withoutWords(units: Units, spans: Spans, removed: Range): Spans {
  let { start, end } = removed;
  while (isLoose(units[start - 1])) {
    start -= 1;
  }
  while (isLoose(units[end])) {
    end += 1;
  }
  // The punctuation can reach into a phrase beside them that holds none of the units.
  const holds = (span: Range) => span.start < removed.end && removed.start < span.end;
  return spans.flatMap((span) =>
    holds(span) ? without(units, [span], { start, end }, isEnd) : [span],
  );
}

/** Ends each phrase that holds some of the units before them, and starts it again after them. */
export function without(
  units: Units,
  spans: Spans,
  removed: Range,
  canEnd: (unit: Unit | undefined) => boolean,
): Spans {
  return spans.flatMap((span) => {
    if (span.end <= removed.start || span.start >= removed.end) {
      return [span];
    }
    let end = removed.start;
    while (end > span.start && !canEnd(units[end - 1])) {
      end -= 1;
    }
    let start = removed.end;
    while (start < span.end && !canEnd(units[start])) {
      start += 1;
    }
    return [
      { start: span.start, end },
      { start, end: span.end },
    ].filter((part) => part.start < part.end);
  });
}

/**
 * The ways to give one kind of phrase these spans: its phrases are cut where they cross those of the other kind, or the
 * other way round.
 */
export function plansWith(content: Content, marker: Marker, changed: Spans): readonly Content[] {
  const others = content.spans[otherMarker(marker)];
  const whole = placed(content, changed);
  return [
    withSpans(content, marker, placed(content, cutWhereCrossing(whole, others)), others),
    withSpans(content, marker, whole, placed(content, cutWhereCrossing(others, whole))),
  ];
}

export function withSpans(content: Content, marker: Marker, spans: Spans, others: Spans): Content {
  return {
    ...content,
    spans: marker === '*' ? { '*': spans, '**': others } : { '*': others, '**': spans },
  };
}

export function otherMarker(marker: Marker): Marker {
  return marker === '*' ? '**' : '*';
}

/** Puts the ends of phrases where Markdown reads asterisks as marks, and not across the ends of links. */
function placed({ units, wrappers }: Content, spans: Spans): Spans {
  const wrappersBeside = finderOfThoseBeside(wrappers);
  const fitted = (whole: Spans) =>
    whole.flatMap((span) => fittedToWrappers(units, span, wrappersBeside(span)));
  return fitted(tidied(units, fitted(spans)));
}

/**
 * Finds the ranges that touch or overlap a span without looking at all of them, which takes seconds on a long text. The
 * ranges are in the order they start; one can lie inside another, so the search goes by the furthest end so far.
 */
function finderOfThoseBeside(ranges: Spans): (span: Range) => Spans {
  let furthest = 0;
  const furthestEnds = ranges.map(({ end }) => {
    furthest = Math.max(furthest, end);
    return furthest;
  });
  const starts = ranges.map(({ start }) => start);
  return (span) =>
    ranges.slice(firstFrom(furthestEnds, span.start), firstFrom(starts, span.end + 1));
}

/** The index of the first of some numbers, in rising order, that is at least `least`. */
function firstFrom(numbers: readonly number[], least: number): number {
  let low = 0;
  let high = numbers.length;
  while (low < high) {
    const middle = (low + high) >> 1;
    if ((numbers[middle] ?? 0) < least) {
      low = middle + 1;
    } else {
      high = middle;
    }
  }
  return low;
}

/** Splits a span that crosses an end of a link into its words before the link, in the link and after it. */
function fittedToWrappers(units: Units, span: Range, wrappers: Spans): Spans {
  const crossed = wrappers.find((words) => {
    const isApart = span.end < words.start || span.start > words.end;
    const isAround = span.start < words.start && span.end > words.end;
    const isInside = span.start >= words.start && span.end <= words.end;
    return !isApart && !isAround && !isInside;
  });
  if (crossed === undefined) {
    return [span];
  }
  return [
    { start: span.start, end: Math.min(span.end, crossed.start - 1) },
    { start: Math.max(span.start, crossed.start), end: Math.min(span.end, crossed.end) },
    { start: Math.max(span.start, crossed.end + 1), end: span.end },
  ]
    .filter(({ start, end }) => start < end && units.slice(start, end).some(isSolid))
    .flatMap((part) => fittedToWrappers(units, part, wrappers));
}

/** Cuts phrases where phrases of the other kind start or end across them, so that marks nest and never cross. */
function cutWhereCrossing(spans: Spans, others: Spans): Spans {
  return spans.flatMap((span) => {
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
    inside?.edge === 'letter' || (inside?.edge === 'punctuation' && outside?.edge !== 'letter')
  );
}
