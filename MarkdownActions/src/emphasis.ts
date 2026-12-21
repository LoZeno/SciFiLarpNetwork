import {
  contentOf,
  firstUnitFrom,
  written,
  type Content,
  type Marker,
  type Spans,
  type Typed,
  type Unit,
  type Units,
} from './content';
import { startOfLine, wordLines } from './lines';
import { marksOf, type NamedRange, type Range } from './markdownTree';
import {
  coverage,
  isSolid,
  joined,
  joinedWithAll,
  otherMarker,
  plansWith,
  without,
  withoutWords,
  withSpans,
} from './phrases';
import { paragraphAround, readingAround, readsAlone } from './paragraph';
import type { TextSelection } from './textSelection';

/**
 * Puts `marker` on both sides of the selected words, `**` for bold or `*` for italic, or takes it away when all of them
 * have it, also when the marked phrase is longer; words beside a marked phrase join it. With nothing but spaces selected
 * the caret ends up between two markers, ready for typing, and pressed again after the typed words it goes past the
 * second one. Markdown reads no emphasis around outer spaces, across paragraphs or around a list marker, so each line is
 * marked by itself and those stay outside. A picture alone on its line, dividers and code blocks stay as they are;
 * inline code and a picture beside words are marked whole. A line on which Markdown cannot show the change stays as it is.
 */
export function wrap(selection: TextSelection, marker: Marker): TextSelection {
  return selection.text.slice(selection.start, selection.end).trim() === ''
    ? wrapCaret(selection, marker)
    : wrapWords(selection, marker);
}

function wrapWords(selection: TextSelection, marker: Marker): TextSelection {
  const content = contentOf(selection.text);
  const before = coverage(content.units, content.spans[marker]);
  const lines = selectedLines(selection, content, before);
  const isMarked = (some: Spans) => isWhollyCovered(content.units, some, before);
  const pressed = (removes: boolean) =>
    pressedWherePossible(
      lines,
      (some) => pressedLines(content, some, marker, removes),
      (some) => failingLines(content, some, marker, removes),
    );
  const added = isMarked(lines) ? null : pressed(false);
  if (added === null && !isMarked(lines)) {
    return selection;
  }
  // Lines that cannot get the marks do not count, so a second press takes them from the others.
  const result = added === null || isMarked(added.lines) ? pressed(true) : added;
  return result?.selection ?? selection;
}

interface PressedLines {
  readonly lines: Spans;
  readonly selection: TextSelection;
}

type PressAll = (lines: Spans) => TextSelection | null;

/** How many lines are few enough to be tried apart from each other. */
const few = 8;

/**
 * Presses as many of the lines as give right marks together. Each try reads the whole text, so with many lines all that
 * read wrong are left out at once; a few are tried again, as a line can read wrong only because of the one beside it.
 */
function pressedWherePossible(
  lines: Spans,
  pressAll: PressAll,
  failingIn: (lines: Spans) => Spans,
): PressedLines | null {
  let kept = lines;
  while (kept.length > few) {
    const selection = pressAll(kept);
    if (selection !== null) {
      const left = lines.filter((line) => !kept.includes(line));
      const pressed = { lines: kept, selection };
      return left.length > few ? pressed : pressedInHalves(left, pressAll, pressed);
    }
    const failing = failingIn(kept);
    if (failing.length === 0) {
      break;
    }
    kept = kept.filter((line) => !failing.includes(line));
  }
  return pressedInHalves(kept, pressAll, null);
}

/** Adds the lines to those pressed before, halving them to find the ones that do not give right marks. */
function pressedInHalves(
  lines: Spans,
  pressAll: PressAll,
  before: PressedLines | null,
): PressedLines | null {
  if (lines.length === 0) {
    return before;
  }
  const all = [...(before?.lines ?? []), ...lines].sort((one, other) => one.start - other.start);
  const selection = pressAll(all);
  if (selection !== null) {
    return { lines: all, selection };
  }
  if (lines.length === 1) {
    return before;
  }
  const half = Math.ceil(lines.length / 2);
  const first = pressedInHalves(lines.slice(0, half), pressAll, before);
  return pressedInHalves(lines.slice(half), pressAll, first);
}

interface LinePlans {
  readonly plans: readonly Content[];
  /** For each unit whether it should have the style after the press. */
  readonly intended: Uint8Array;
}

function linePlans(content: Content, lines: Spans, marker: Marker, removes: boolean): LinePlans {
  const { units, spans } = content;
  const intended = coverage(units, spans[marker]);
  for (const line of lines) {
    intended.fill(removes ? 0 : 1, line.start, line.end);
  }
  if (removes) {
    const left = lines.reduce<Spans>(
      (current, line) => withoutWords(units, current, line),
      spans[marker],
    );
    return { plans: plansWith(content, marker, left), intended };
  }
  const whole = joinedWithAll(units, spans[marker], lines);
  const apart = joinedWithAll(units, spans[marker], lines, 'adjacent');
  // Joined across punctuation, a phrase can need marks where Markdown reads none.
  const changes = whole.length === apart.length ? [whole] : [whole, apart];
  return { plans: changes.flatMap((changed) => plansWith(content, marker, changed)), intended };
}

function pressedLines(
  content: Content,
  lines: Spans,
  marker: Marker,
  removes: boolean,
): TextSelection | null {
  const { units, spans } = content;
  const { plans, intended } = linePlans(content, lines, marker, removes);
  for (const plan of plans) {
    const after = coverage(units, plan.spans[marker]);
    const selected = removes ? wholeOf(lines) : covered(lines, after);
    const other = otherMarker(marker);
    const keepsOther = hasStyles(
      units,
      coverage(units, plan.spans[other]),
      coverage(units, spans[other]),
    );
    if (selected !== null && hasStyles(units, after, intended) && keepsOther) {
      const result = written(plan, selected);
      const read = contentOf(result.text);
      if (hasPhrasesOf(read, plan) && isSame(read.structure, content.structure)) {
        return result;
      }
    }
  }
  return null;
}

/** The lines that do not get the style, or that Markdown does not read as planned when all are pressed together. */
function failingLines(content: Content, lines: Spans, marker: Marker, removes: boolean): Spans {
  const { units } = content;
  const { plans, intended } = linePlans(content, lines, marker, removes);
  const [plan = content] = plans;
  const after = coverage(units, plan.spans[marker]);
  const planned = readingOfLines(plan);
  const read = readingOfLines(contentOf(written(plan, wholeOf(lines)).text));
  let lineNumber = 0;
  let position = 0;
  return lines.filter(({ start, end }) => {
    for (; position < start; position += 1) {
      lineNumber += units[position]?.kind === 'newline' ? 1 : 0;
    }
    const selected = units.slice(start, end);
    const isStyled = hasStyles(selected, after.slice(start, end), intended.slice(start, end));
    return !isStyled || planned[lineNumber] !== read[lineNumber];
  });
}

/**
 * For each line of a text its characters, each with its styles and what starts at it, such as a link or a list item, to
 * compare two readings line by line.
 */
function readingOfLines({ text, units, spans, structure }: Content): readonly string[] {
  const italic = coverage(units, spans['*']);
  const bold = coverage(units, spans['**']);
  const names = new Map<number, string>();
  for (const { name, start } of structure) {
    names.set(start, `${names.get(start) ?? ''}<${name}>`);
  }
  return units
    .map(({ at, length, kind }, index) =>
      kind === 'newline'
        ? '\n'
        : `${names.get(index) ?? ''}${text.slice(at, at + length)}${italic[index]}${bold[index]}`,
    )
    .join('')
    .split('\n');
}

/**
 * A press at a caret reads the text many times, so it is done in the paragraph alone when that gives the same marks as
 * in the whole text, before the press and after it.
 */
function wrapCaret(selection: TextSelection, marker: Marker): TextSelection {
  const { text, start: caret } = selection;
  const paragraph = selection.end === caret ? paragraphAround(text, caret) : null;
  if (paragraph === null || !readsAlone(text, paragraph)) {
    return wrapCaretIn(selection, marker);
  }
  const { start, end } = paragraph;
  const position = caret - start;
  const alone = { text: text.slice(start, end), start: position, end: position };
  const pressed = wrapCaretIn(alone, marker);
  const result = {
    text: text.slice(0, start) + pressed.text + text.slice(end),
    start: start + pressed.start,
    end: start + pressed.end,
  };
  const changed = { start, end: start + pressed.text.length };
  const isRight =
    readsAlone(result.text, changed) &&
    readingAround(result.text, changed) === readingAround(text, paragraph);
  return isRight ? result : wrapCaretIn(selection, marker);
}

function wrapCaretIn(selection: TextSelection, marker: Marker): TextSelection {
  const text = withMarksAfterSpaces(selection.text, selection.end);
  const { atoms, untouchable, addresses } = marksOf(text);
  const atom = atoms.find(({ start, end }) => start < selection.end && selection.end < end);
  const caret = atom?.end ?? selection.end;
  // The empty marks of an earlier press, alone on their line, read as a divider.
  if (
    !isBetweenAsterisks(text, caret) &&
    [...untouchable, ...addresses].some(({ start, end }) => start <= caret && caret <= end)
  ) {
    return selection;
  }
  const ended = selection.start === selection.end ? pastTypedSpaces(text, caret, marker) : null;
  return (
    ended ?? rejoinedCaret(text, caret, marker) ?? pressedCaret(text, caret, marker) ?? selection
  );
}

/**
 * A style started right after a word, with a space typed next, leaves asterisks before that space, where Markdown reads
 * no marks. Moves them past the space when that gives the asterisks after the caret their pair.
 */
function withMarksAfterSpaces(text: string, caret: number): string {
  if (text[caret] !== '*') {
    return text;
  }
  const lineStart = startOfLine(text, caret);
  let end = caret;
  while (end > lineStart && !(text[end - 1] === '*' && text[end] === ' ')) {
    end -= 1;
  }
  // Asterisks that end a phrase before them stay where they are.
  const closed = marksOf(text.slice(0, end)).phrases.map(({ close }) => close.end);
  let start = end;
  while (start > lineStart && text[start - 1] === '*' && !closed.includes(start)) {
    start -= 1;
  }
  let words = end;
  while (words < caret && text[words] === ' ') {
    words += 1;
  }
  const isAfterWord = start > lineStart && !/[\s\\]/.test(text[start - 1] ?? '');
  const isInAtom = marksOf(text).atoms.some((atom) => atom.start < end && start < atom.end);
  if (start === end || !isAfterWord || isInAtom) {
    return text;
  }
  const moved =
    text.slice(0, start) + text.slice(end, words) + text.slice(start, end) + text.slice(words);
  const looseIn = (one: string) =>
    asterisksIn(contentOf(withTyped(one, { characters: 'x', caret })));
  return looseIn(moved) < looseIn(text) ? moved : text;
}

/**
 * Takes back a press that ended phrases at the caret: gives the text from which the same press makes this one. Ending a
 * phrase can cut it in more than two, or end one of the other kind too, so the ways to join them are tried in turn.
 */
function rejoinedCaret(text: string, caret: number, marker: Marker): TextSelection | null {
  if (text[caret - 1] !== '*') {
    return null;
  }
  const typed = { characters: 'x', caret };
  for (const content of [contentOf(text, typed), contentOf(withTyped(text, typed))]) {
    for (const whole of joinedAtCaret(content, caret, marker)) {
      const index = firstUnitFrom(content.units, caret);
      const { text: changed, start } = written(whole, { start: index, end: index + 1 });
      const before = changed.slice(0, start) + changed.slice(start + 1);
      const isMoved = before !== text || start !== caret;
      const again = isMoved ? pressedCaret(before, start, marker) : null;
      if (again?.text === text && again.start === caret) {
        return { text: before, start, end: start };
      }
    }
  }
  return withoutEmptyMarks(text, caret, marker);
}

/** Takes away the marks right around the caret when the same press at the caret without them makes this text. */
function withoutEmptyMarks(text: string, caret: number, marker: Marker): TextSelection | null {
  const start = caret - marker.length;
  const end = caret + marker.length;
  if (text.slice(Math.max(0, start), end) !== marker + marker) {
    return null;
  }
  const before = text.slice(0, start) + text.slice(end);
  // Without the two asterisks of a mark that opens or closes a phrase, the other mark has no pair.
  if (asterisksIn(contentOf(before)) >= asterisksIn(contentOf(text))) {
    return null;
  }
  const again = pressedCaret(before, start, marker);
  return again?.text === text && again.start === caret ? { text: before, start, end: start } : null;
}

/** The ways to join the phrases on both sides of what is typed at a caret: those of both kinds, then those of one. */
function joinedAtCaret(content: Content, caret: number, marker: Marker): readonly Content[] {
  const { units, spans } = content;
  const index = firstUnitFrom(units, caret);
  const other = otherMarker(marker);
  const wholes = joinedAround(units, spans[marker], index);
  const others = joinedAround(units, spans[other], index);
  return [...others, spans[other]].flatMap((ofOther) =>
    wholes.map((whole) => withSpans(content, marker, whole, ofOther)),
  );
}

/** The spans with those on both sides of a unit joined, reaching from far to near, without ways that come out equal. */
function joinedAround(units: Units, spans: Spans, index: number): readonly Spans[] {
  if (isHeld(spans, index)) {
    return [];
  }
  const ways = new Map<string, Spans>();
  for (const reach of ['all', 'next', 'touching'] as const) {
    const way = joined(units, spans, { start: index, end: index + 1 }, reach);
    const whole = way.find(({ start, end }) => start < index && index < end);
    if (whole !== undefined) {
      ways.set(`${whole.start}-${whole.end}`, way);
    }
  }
  return [...ways.values()];
}

/** Ends a phrase after its words when spaces were typed after them, where Markdown reads no closing marks. */
function pastTypedSpaces(text: string, caret: number, marker: Marker): TextSelection | null {
  const lineStart = startOfLine(text, caret);
  const words = text.slice(0, lineStart) + text.slice(lineStart, caret).trimEnd();
  if (words.length === caret || text[caret] !== '*') {
    return null;
  }
  const trimmed = words + text.slice(caret);
  const read = contentOf(trimmed, { characters: 'x', caret: words.length });
  if (!isHeld(read.spans[marker], firstUnitFrom(read.units, words.length))) {
    return null;
  }
  // Marks that close a phrase can seem to open the next one after a space, but then others are left without a pair.
  if (isBeforePhrase(text, caret) && asterisksIn(contentOf(text)) <= asterisksIn(read)) {
    return null;
  }
  const ended = pressedCaret(trimmed, words.length, marker);
  if (ended === null) {
    return null;
  }
  const spaces = text.slice(words.length, caret);
  const end = ended.start + spaces.length;
  const changed = ended.text.slice(0, ended.start) + spaces + ended.text.slice(ended.start);
  return { text: changed, start: end, end };
}

/** The result of a press at a caret. */
interface PressedCaret extends TextSelection {
  /** Whether what is typed next still has the style of the other kind, or still does not have it. */
  readonly keepsOther: boolean;
}

/** Presses with something typed at the caret, checks what Markdown reads, and takes it out again. */
function pressedCaret(text: string, caret: number, marker: Marker): TextSelection | null {
  const best = bestCaretPress(text, caret, marker);
  return best === null ? null : { text: best.text, start: best.start, end: best.end };
}

/**
 * After punctuation or a link marks close only before a space, so at the edge of a word ending a phrase tries a space
 * too, and a word after that space when the phrase of the other kind should go on.
 */
function bestCaretPress(text: string, caret: number, marker: Marker): PressedCaret | null {
  const letter = { characters: 'x', caret };
  const space = { characters: ' ', caret };
  const result = pressedLetter(text, letter, space, marker);
  if (!isAtWordEdge(text, caret)) {
    return result;
  }
  const beforeSpace = contentOf(text, space);
  if (!isHeld(beforeSpace.spans[marker], firstUnitFrom(beforeSpace.units, caret))) {
    return result;
  }
  const ended = pressedTyped(text, space, beforeSpace, marker);
  const word = { characters: ' x', caret };
  const beforeWord = contentOf(text, word);
  const isInBoth = isHeld(
    beforeWord.spans[otherMarker(marker)],
    firstUnitFrom(beforeWord.units, caret),
  );
  const continued = isInBoth ? pressedTyped(text, word, beforeWord, marker) : null;
  const found = [result, ended, continued].filter((press) => press !== null);
  const keeping = found.filter(({ keepsOther }) => keepsOther);
  return fullest(keeping.length > 0 ? keeping : found);
}

/** The press that leaves the most characters in their phrases, and of those the one with the shortest text. */
function fullest(presses: readonly PressedCaret[]): PressedCaret | null {
  const [first = null, ...others] = presses;
  return others.reduce((best, press) => {
    const more = charactersHeld(press) - charactersHeld(best ?? press);
    const isShorter = press.text.length < (best ?? press).text.length;
    return more > 0 || (more === 0 && isShorter) ? press : best;
  }, first);
}

/**
 * Whether a space, an end of the text or an underscore is beside the caret, or beside the asterisks around it. A letter
 * right beside `_words_` stops their underscores from being marks, where a space does not.
 */
function isAtWordEdge(text: string, caret: number): boolean {
  let before = caret - 1;
  while (text[before] === '*') {
    before -= 1;
  }
  let after = caret;
  while (text[after] === '*') {
    after += 1;
  }
  return [text[before], text[after]].some((character = ' ') => /[\s_]/.test(character));
}

function charactersHeld({ text }: TextSelection): number {
  const { units, spans } = contentOf(text);
  const held = [...coverage(units, spans['*']), ...coverage(units, spans['**'])];
  return held.filter(Boolean).length;
}

function pressedLetter(
  text: string,
  letter: Typed,
  space: Typed,
  marker: Marker,
): PressedCaret | null {
  const asWritten = contentOf(text, letter);
  const clearest = clearestReading(text, letter, space);
  if (clearest === null) {
    return null;
  }
  const isSameAsWritten =
    String(stylesOfOthers(clearest[1], letter.caret)) ===
    String(stylesOfOthers(asWritten, letter.caret));
  // A space takes no style at the end of a phrase, so when only a space keeps the styles the marks count as written.
  const pressed =
    clearest[0] === space && isSameAsWritten ? pressedTyped(text, letter, asWritten, marker) : null;
  return pressed ?? pressedTyped(text, ...clearest, marker);
}

/**
 * Empty marks around the caret count only once something is typed, so there the text is read with a letter or a space in
 * it, whichever gives the most styles. When typing would take a style from a word, the marks are read as they are,
 * unless they hold nothing but what is typed: next to other marks those of an earlier press can read as something else.
 * Null when typing would move a style from one word to another, as then nobody can tell which reading is meant.
 */
function clearestReading(
  text: string,
  letter: Typed,
  space: Typed,
): readonly [Typed, Content] | null {
  const { caret } = letter;
  const asWritten = contentOf(text, letter);
  if (text[caret - 1] !== '*' && text[caret] !== '*') {
    return [letter, asWritten];
  }
  const styles = stylesOfOthers(asWritten, caret);
  const isInsideMark = marksOf(text)
    .phrases.flatMap(({ open, close }) => [open, close])
    .some(({ start, end }) => start < caret && caret < end);
  let clearest: readonly [Typed, Content] | null = null;
  let most = -1;
  for (const typed of [letter, space]) {
    const reading = contentOf(withTyped(text, typed));
    const others = stylesOfOthers(reading, caret);
    if (!isInsideMark && isEvenlyMarked(text, caret) && isAlone(reading, caret)) {
      return [typed, reading];
    }
    const isLosing = styles.some((held, index) => held && !others[index]);
    const isGaining = others.some((held, index) => held && !styles[index]);
    if (typed === letter && isLosing && isGaining) {
      return isBeforePhrase(text, caret) ? [letter, asWritten] : null;
    }
    const count = others.filter(Boolean).length;
    if (count > most && !isLosing) {
      // A letter right after `_words_` stops its underscores from being marks.
      const keepsWrappers = reading.wrappers.length >= asWritten.wrappers.length;
      clearest = keepsWrappers ? [typed, reading] : [letter, asWritten];
      most = count;
    }
  }
  return clearest;
}

/** Whether a pair of marks holds what is typed at the caret and nothing else. */
function isAlone({ units, spans }: Content, caret: number): boolean {
  const typed = firstUnitFrom(units, caret);
  return [...spans['*'], ...spans['**']].some(
    ({ start, end }) => start === typed && end === typed + 1,
  );
}

/** Whether there are as many asterisks before the caret as after it. */
function isEvenlyMarked(text: string, caret: number): boolean {
  let count = 0;
  while (text[caret - 1 - count] === '*' && text[caret + count] === '*') {
    count += 1;
  }
  return text[caret - 1 - count] !== '*' && text[caret + count] !== '*';
}

/** Whether the asterisks after the caret open a phrase, with none before the caret. */
function isBeforePhrase(text: string, caret: number): boolean {
  return text[caret - 1] !== '*' && marksOf(text).phrases.some(({ open }) => open.start === caret);
}

/** How many asterisks of a text are no marks. */
function asterisksIn({ text }: Content): number {
  return text.split('*').length - 1;
}

function isBetweenAsterisks(text: string, caret: number): boolean {
  return text[caret - 1] === '*' && text[caret] === '*';
}

/**
 * Whether each word and symbol is italic and whether it is bold, without what is typed at the caret and without
 * asterisks, which can be marks in one reading and text in another.
 */
function stylesOfOthers({ text, units, spans }: Content, caret: number): readonly boolean[] {
  const typed = firstUnitFrom(units, caret);
  const others = units.flatMap((unit, index) =>
    isSolid(unit) && index !== typed && text[unit.at] !== '*' ? [index] : [],
  );
  return (['*', '**'] as const).flatMap((marker) => {
    const held = coverage(units, spans[marker]);
    return others.map((index) => held[index] === 1);
  });
}

function withTyped(text: string, { characters, caret }: Typed): string {
  return text.slice(0, caret) + characters + text.slice(caret);
}

function pressedTyped(
  text: string,
  typed: Typed,
  content: Content,
  marker: Marker,
): PressedCaret | null {
  const { units, spans } = content;
  const index = firstUnitFrom(units, typed.caret);
  const { length } = typed.characters;
  const position = { start: index, end: index + length };
  const other = otherMarker(marker);
  const structures = [contentOf(withTyped(text, typed)).structure, contentOf(text).structure];
  const isElsewhere = units.map((_, unit) => unit < position.start || unit >= position.end);
  for (const plan of caretPlans(content, position, marker)) {
    const { text: changed, start } = written(plan, position);
    const keepsStyles = (['*', '**'] as const).every((kind) => {
      const intended = coverage(units, spans[kind]);
      const after = coverage(units, plan.spans[kind]);
      if (units.some((unit, at) => unit.kind === 'wrapper' && after[at] !== intended[at])) {
        return false;
      }
      return hasStyles(
        units,
        after,
        intended.map((held, unit) => (isElsewhere[unit] ? held : (after[unit] ?? 0))),
      );
    });
    const read = contentOf(changed);
    const isRight =
      keepsStyles &&
      changed.startsWith(typed.characters, start) &&
      hasPhrasesOf(read, plan) &&
      [read.structure, withoutUnits(read.structure, position)].some((after) =>
        structures.some((before) => isSame(before, after)),
      );
    if (isRight) {
      return {
        text: changed.slice(0, start) + changed.slice(start + length),
        start,
        end: start,
        keepsOther: isHeld(plan.spans[other], index) === isHeld(spans[other], index),
      };
    }
  }
  return null;
}

/** Ends a phrase that holds the caret, if need be with the phrase of the other kind, or starts one there. */
function caretPlans(content: Content, position: Range, marker: Marker): readonly Content[] {
  const { units, spans } = content;
  if (!isHeld(spans[marker], position.start)) {
    // Marks do not open before a space, so with nothing typed yet they would break a phrase that follows one.
    const whole = joined(units, spans[marker], position, 'next');
    const isFirst = whole.some(({ start }) => start === position.start);
    // Nor do they close after a space, so a phrase before one goes on only where nothing but typing can follow.
    const next = units[position.end];
    const isBeforeWord =
      next !== undefined && next.edge !== 'space' && whole.some(({ end }) => end === position.end);
    if (!isFirst && !isBeforeWord) {
      return plansWith(content, marker, whole);
    }
    // Punctuation between the caret and a phrase stays as it is, unless marks beside it would not count.
    return [
      ...plansWith(content, marker, joined(units, spans[marker], position, 'adjacent')),
      ...plansWith(content, marker, joined(units, spans[marker], position, 'touching')),
    ];
  }
  const isNoSpace = (unit: Unit | undefined) => unit?.edge !== 'space';
  const changed = without(units, spans[marker], position, isNoSpace);
  const others = without(units, spans[otherMarker(marker)], position, isNoSpace);
  return [
    ...plansWith(content, marker, changed),
    ...plansWith(withSpans(content, marker, spans[marker], others), marker, changed),
  ];
}

function isHeld(spans: Spans, index: number): boolean {
  return spans.some(({ start, end }) => start <= index && index < end);
}

/**
 * The selected units of every line that can be emphasised, without the spaces around them, or the asterisks that are
 * text and do not have the style yet.
 */
function selectedLines(
  { text, start, end }: TextSelection,
  { units, structure }: Content,
  held: Uint8Array,
): Spans {
  // An item with no words yet, such as a last line of only `-`.
  const bareMarkers = new Set(
    structure.filter(({ name }) => name === 'ListMark').map((mark) => `${mark.start}-${mark.end}`),
  );
  const closingHashes = new Map(
    structure.filter(({ name }) => name === 'HeaderMark').map((mark) => [mark.end, mark.start]),
  );
  const { addresses } = marksOf(text);
  const isInAddress = (line: Range) =>
    addresses.some((address) => address.start < line.end && line.start < address.end);
  const isLooseAsterisk = (index: number) => {
    const unit = units[index];
    return unit?.length === 1 && text[unit.source] === '*' && held[index] !== 1;
  };
  return wordLines(text).flatMap((line) => {
    const written = withoutSpaces(units, unitsOf(units, line));
    const wordsEnd = closingHashes.get(written.end) ?? written.end;
    const whole = withoutSpaces(units, { ...written, end: wordsEnd });
    const isPicture = whole.end - whole.start === 1 && units[whole.start]?.kind === 'picture';
    if (isPicture || isInAddress(line) || bareMarkers.has(`${whole.start}-${whole.end}`)) {
      return [];
    }
    const from = Math.max(start, line.start);
    const to = Math.min(end, line.end);
    const selected = unitsOf(units, { start: from, end: to });
    const inside = { ...selected, end: Math.min(selected.end, wordsEnd) };
    const words = withoutSpaces(units, withoutOuter(isLooseAsterisk, units, inside));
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

/**
 * The range without the asterisks before its first word and after its last, and without the punctuation outside those:
 * Markdown would read such an asterisk with the marks around it.
 */
function withoutOuter(
  isAsterisk: (index: number) => boolean,
  units: Units,
  { start, end }: Range,
): Range {
  let first = start;
  while (first < end && units[first]?.kind === 'filler') {
    first += 1;
  }
  if (first === end) {
    return { start, end };
  }
  let last = end;
  while (units[last - 1]?.kind === 'filler') {
    last -= 1;
  }
  let words = { start: first, end: last };
  while (words.start > start && !isAsterisk(words.start - 1)) {
    words = { ...words, start: words.start - 1 };
  }
  while (words.end < end && !isAsterisk(words.end)) {
    words = { ...words, end: words.end + 1 };
  }
  return words;
}

/** Whether every selected word and symbol is held, or every character when there are none. */
function isWhollyCovered(units: Units, lines: Spans, held: Uint8Array): boolean {
  const selected = lines.flatMap(({ start, end }) =>
    Array.from({ length: end - start }, (_, offset) => start + offset),
  );
  const solid = selected.filter((index) => isSolid(units[index]));
  return (solid.length > 0 ? solid : selected).every((index) => held[index] === 1);
}

/** From the first to the last selected unit that has the style, or null when none has it. */
function covered(lines: Spans, held: Uint8Array): Range | null {
  let { start, end } = wholeOf(lines);
  while (start < end && held[start] !== 1) {
    start += 1;
  }
  while (start < end && held[end - 1] !== 1) {
    end -= 1;
  }
  return start < end ? { start, end } : null;
}

function wholeOf(lines: Spans): Range {
  return { start: lines[0]?.start ?? 0, end: lines.at(-1)?.end ?? 0 };
}

/** Whether every word and picture has the style it should; punctuation and symbols may have to stay without. */
function hasStyles(units: Units, held: Uint8Array, intended: Uint8Array): boolean {
  return units.every(
    ({ kind }, index) => (kind !== 'word' && kind !== 'picture') || held[index] === intended[index],
  );
}

/** Whether what the Markdown parser reads has the words and the phrases of the plan. */
function hasPhrasesOf(read: Content, plan: Content): boolean {
  return (
    read.text === plan.text &&
    (['*', '**'] as const).every((marker) => {
      const expected = coverage(plan.units, plan.spans[marker]);
      return coverage(read.units, read.spans[marker]).every(
        (held, index) => held === expected[index],
      );
    })
  );
}

/** Whether two texts have the same links, lists and other things around the same units. */
function isSame(one: readonly NamedRange[], other: readonly NamedRange[]): boolean {
  return JSON.stringify(one) === JSON.stringify(other);
}

/** The structure as it is without some units beside each other, leaving out what held nothing else. */
function withoutUnits(structure: readonly NamedRange[], units: Range): readonly NamedRange[] {
  const moved = (index: number) => index - Math.max(0, Math.min(index, units.end) - units.start);
  return structure
    .map(({ name, start, end }) => ({ name, start: moved(start), end: moved(end) }))
    .filter(({ start, end }) => start < end);
}
