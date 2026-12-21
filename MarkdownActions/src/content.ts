import { marksOf, type EmphasisPhrase, type NamedRange, type Range } from './markdownTree';

export type Marker = '*' | '**';

/**
 * One character of a text, or something no mark may split: a picture, inline code, an escaped character, an entity, or
 * an end of a link or of a phrase with underscores.
 */
export interface Unit {
  /** Where it starts in the text, and in the content, which is the text without the marks of its phrases. */
  readonly source: number;
  readonly at: number;
  readonly length: number;
  /** How Markdown sees its first and last character when it decides whether asterisks beside it are marks. */
  readonly edge: 'space' | 'punctuation' | 'letter';
  readonly kind: 'word' | 'symbol' | 'picture' | 'wrapper' | 'newline' | 'filler';
}

export type Units = readonly Unit[];
export type Spans = readonly Range[];

/** A text as its units and, for each marker, the ranges of units its phrases hold. */
export interface Content {
  readonly text: string;
  readonly units: Units;
  readonly spans: Readonly<Record<Marker, Spans>>;
  /** The units between the ends of each link and of each phrase with underscores. */
  readonly wrappers: Spans;
  /** Everything else in the text, such as links and lists, with the units each holds. */
  readonly structure: readonly NamedRange[];
}

const punctuationOrSymbol = /[\p{P}\p{S}]/u;
const symbol = /\p{S}/u;
const space = /\s/;

/** What is typed next at a caret, such as a letter, or a space and a letter. */
export interface Typed {
  readonly characters: string;
  readonly caret: number;
}

/** Reads a text; what is typed next at a caret becomes units of its own, in the phrases that hold the caret. */
export function contentOf(source: string, typed: Typed | null = null): Content {
  const { phrases: found, atoms, wrappers, others } = marksOf(source);
  const phrases = typed === null ? found : pairedAround(found, typed.caret);
  const marks = phrases.flatMap(({ open, close }) => [open, close]).sort(byStart);
  const units: Unit[] = [];
  let text = '';
  let position = 0;
  let nextMark = 0;
  let nextAtom = 0;
  let isTyped = false;
  const addTyped = () => {
    if (typed !== null && !isTyped && position >= typed.caret) {
      for (const character of typed.characters) {
        units.push({ source: typed.caret, at: text.length, length: 0, ...kindOf(character) });
        text += character;
      }
      isTyped = true;
    }
  };
  while (position < source.length) {
    addTyped();
    const mark = marks[nextMark];
    const atom = atoms[nextAtom];
    if (mark?.start === position) {
      position = mark.end;
      nextMark += 1;
    } else if (atom?.start === position) {
      const { kind } = atom;
      const length = atom.end - atom.start;
      units.push({ source: position, at: text.length, length, edge: 'punctuation', kind });
      text += source.slice(atom.start, atom.end);
      position = atom.end;
      nextAtom += 1;
    } else {
      const character = String.fromCodePoint(source.codePointAt(position) ?? 0);
      const { length } = character;
      units.push({ source: position, at: text.length, length, ...kindOf(character) });
      text += character;
      position += length;
    }
  }
  addTyped();
  const spanOf = ({ start, end }: Range) => {
    const last = firstUnitFrom(units, end);
    const more = typed !== null && end === typed.caret ? typed.characters.length : 0;
    return { start: firstUnitFrom(units, start), end: last + more };
  };
  const spansOf = (marker: Marker) =>
    phrases
      .filter((phrase) => phrase.marker === marker)
      .map(({ open, close }) => spanOf({ start: open.end, end: close.start }));
  return {
    text,
    units,
    spans: { '*': spansOf('*'), '**': spansOf('**') },
    wrappers: wrappers.map(spanOf),
    structure: others
      .map(({ name, ...range }) => ({ name, ...spanOf(range) }))
      .filter(({ start, end }) => start < end),
  };
}

/**
 * The parser reads the end of `***words***` as `**` and then `*`. With a caret after the first asterisk the italic has
 * ended and the bold goes on, so there the two phrases, which hold the same words, change places.
 */
function pairedAround(
  phrases: readonly EmphasisPhrase[],
  caret: number,
): readonly EmphasisPhrase[] {
  const bold = phrases.find(({ close }) => close.start < caret && caret < close.end);
  const italic = phrases.find(
    ({ open, close }) => open.end === bold?.open.start && close.start === bold.close.end,
  );
  if (bold === undefined || italic === undefined) {
    return phrases;
  }
  const openEnd = bold.open.end;
  const closeStart = bold.close.start;
  return [
    ...phrases.filter((phrase) => phrase !== bold && phrase !== italic),
    {
      marker: '**',
      open: { start: italic.open.start, end: openEnd - 1 },
      close: { start: caret, end: italic.close.end },
    },
    {
      marker: '*',
      open: { start: openEnd - 1, end: openEnd },
      close: { start: closeStart, end: caret },
    },
  ];
}

function byStart(one: Range, other: Range): number {
  return one.start - other.start;
}

function kindOf(character: string): Pick<Unit, 'edge' | 'kind'> {
  if (space.test(character)) {
    return { edge: 'space', kind: character === '\n' ? 'newline' : 'filler' };
  }
  if (!punctuationOrSymbol.test(character)) {
    return { edge: 'letter', kind: 'word' };
  }
  return { edge: 'punctuation', kind: symbol.test(character) ? 'symbol' : 'filler' };
}

/** The index of the first unit that starts at a position of the text or after it. */
export function firstUnitFrom(units: Units, position: number): number {
  let low = 0;
  let high = units.length;
  while (low < high) {
    const middle = (low + high) >> 1;
    if ((units[middle]?.source ?? 0) < position) {
      low = middle + 1;
    } else {
      high = middle;
    }
  }
  return low;
}

/** The text of the content with the marks of its phrases, and where in it a range of units starts and ends. */
export function written({ text, units, spans }: Content, selected: Range) {
  const asterisks = new Map<number, number>();
  for (const marker of ['*', '**'] as const) {
    for (const { start, end } of spans[marker]) {
      asterisks.set(start, (asterisks.get(start) ?? 0) + marker.length);
      asterisks.set(end, (asterisks.get(end) ?? 0) + marker.length);
    }
  }
  let result = '';
  let copied = 0;
  let start = 0;
  let end = 0;
  const boundaries = new Set([...asterisks.keys(), selected.start, selected.end]);
  for (const boundary of [...boundaries].sort((one, other) => one - other)) {
    const at = units[boundary]?.at ?? text.length;
    result += text.slice(copied, at);
    copied = at;
    if (boundary === selected.end) {
      end = result.length;
    }
    result += '*'.repeat(asterisks.get(boundary) ?? 0);
    if (boundary === selected.start) {
      start = result.length;
    }
  }
  return { text: result + text.slice(copied), start, end };
}
