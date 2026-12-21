import { marksOf, type EmphasisPhrase, type Range } from './markdownTree';

export type Marker = '*' | '**';

/**
 * One character of a text, or a picture, inline code, an escaped character or an entity, which no mark may split.
 */
export interface Unit {
  /** Where it starts in the text, and in the content, which is the text without the marks of its phrases. */
  readonly source: number;
  readonly at: number;
  readonly length: number;
  /** How Markdown sees its first and last character when it decides whether asterisks beside it are marks. */
  readonly edge: 'space' | 'punctuation' | 'letter' | 'caret';
  readonly kind: 'word' | 'symbol' | 'picture' | 'newline' | 'filler';
}

/** A text as its units and, for each marker, the ranges of units its phrases hold. */
export interface Content {
  readonly text: string;
  readonly units: readonly Unit[];
  readonly spans: Readonly<Record<Marker, readonly Range[]>>;
  /** The other things in the text, such as links, each with the units it holds; the same before and after a press. */
  readonly structure: string;
}

const punctuationOrSymbol = /[\p{P}\p{S}]/u;
const symbol = /\p{S}/u;
const space = /\s/;

export function contentOf(source: string): Content {
  const { phrases, atoms, others } = marksOf(source);
  const marks = phrases.flatMap(({ open, close }) => [open, close]).sort(byStart);
  const units: Unit[] = [];
  let text = '';
  let position = 0;
  let nextMark = 0;
  let nextAtom = 0;
  while (position < source.length) {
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
  const spansOf = (marker: Marker) =>
    phrases.filter((phrase) => phrase.marker === marker).map((phrase) => spanOf(units, phrase));
  const structure = others
    .map(
      ({ name, start, end }) =>
        `${name} ${firstUnitFrom(units, start)} ${firstUnitFrom(units, end)}`,
    )
    .join('\n');
  return { text, units, spans: { '*': spansOf('*'), '**': spansOf('**') }, structure };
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

function spanOf(units: readonly Unit[], { open, close }: EmphasisPhrase): Range {
  return { start: firstUnitFrom(units, open.end), end: firstUnitFrom(units, close.start) };
}

/** The index of the first unit that starts at a position of the text or after it. */
export function firstUnitFrom(units: readonly Unit[], position: number): number {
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

/** The content with a caret as a unit of its own, inside the phrases whose marks stand on both sides of it. */
export function withCaret(source: string, content: Content, caret: number) {
  const index = firstUnitFrom(content.units, caret);
  const { phrases } = marksOf(source);
  const spansOf = (marker: Marker) =>
    phrases
      .filter((phrase) => phrase.marker === marker)
      .map((phrase) => {
        const { start, end } = spanOf(content.units, phrase);
        const isBefore = phrase.close.start < caret;
        const isAfter = phrase.open.end > caret;
        return { start: isAfter ? start + 1 : start, end: isBefore ? end : end + 1 };
      });
  const at = content.units[index]?.at ?? content.text.length;
  const units: readonly Unit[] = [
    ...content.units.slice(0, index),
    { source: caret, at, length: 0, edge: 'caret', kind: 'filler' },
    ...content.units.slice(index),
  ];
  return {
    index,
    content: { ...content, units, spans: { '*': spansOf('*'), '**': spansOf('**') } },
  };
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
