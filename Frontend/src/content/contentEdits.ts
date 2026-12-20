/** A text and its selection, before or after a toolbar change. */
export interface TextSelection {
  readonly text: string;
  readonly start: number;
  readonly end: number;
}

type Range = Omit<TextSelection, 'text'>;

/** The list, quote and heading markers at the start of a line. */
const lineMarkers = /^\s*(?:(?:[-*+>]|#{1,6}|\d{1,9}[.)]) )*/;
const divider = /^(?:[-*_=] *){3,}$/;
const onlyPicture = /^!\[[^\]]*\](?:\([^)]*\)|\[[^\]]*\])$/;
const codeFence = /^(?:`{3}(?=`*[^`]*$)|~{3})/;

/**
 * Puts `marker` on both sides of the selected words, such as `**` for bold; with nothing but spaces selected the caret
 * ends up between the two markers, ready for typing. Markdown reads no emphasis around outer spaces, across paragraphs
 * or around a list marker, so each line is marked by itself and those stay outside. Pictures, dividers and code blocks
 * stay as they are.
 */
export function wrap({ text, start, end }: TextSelection, marker: string): TextSelection {
  const words = selectedWords({ text, start, end });
  if (words.length === 0 && text.slice(start, end).trim() !== '') {
    return { text, start, end };
  }
  const ranges = words.length > 0 ? words : [{ start: end, end }];
  const marked = ranges.reduceRight(
    (body, range) =>
      body.slice(0, range.start) +
      marker +
      body.slice(range.start, range.end) +
      marker +
      body.slice(range.end),
    text,
  );
  return {
    text: marked,
    start: (ranges[0]?.start ?? end) + marker.length,
    end: (ranges.at(-1)?.end ?? end) + marker.length * (2 * ranges.length - 1),
  };
}

/** The selected words of every line that can be emphasised, without the spaces around them. */
function selectedWords({ text, start, end }: TextSelection): readonly Range[] {
  return emphasisableLines(text).flatMap((line) => {
    const from = Math.max(start, line.start);
    const selected = text.slice(from, Math.max(from, Math.min(end, line.end)));
    const words = selected.trim();
    const wordsStart = from + selected.length - selected.trimStart().length;
    return words === '' ? [] : [{ start: wordsStart, end: wordsStart + words.length }];
  });
}

/** The lines without their markers, leaving out pictures, dividers and code blocks. */
function emphasisableLines(text: string): readonly Range[] {
  const lines: Range[] = [];
  let openFence = '';
  let lineStart = 0;
  for (const line of text.split('\n')) {
    const markers = lineMarkers.exec(line)?.[0].length ?? 0;
    const words = line.slice(markers).trim();
    const fence = codeFence.exec(words)?.[0] ?? '';
    if (openFence !== '') {
      openFence = fence === openFence ? '' : openFence;
    } else if (fence !== '') {
      openFence = fence;
    } else if (!divider.test(line.trim()) && !onlyPicture.test(words)) {
      lines.push({ start: lineStart + markers, end: lineStart + line.length });
    }
    lineStart += line.length + 1;
  }
  return lines;
}

/**
 * Starts every line the selection touches with the prefix for its position, counting from 1; blank lines between
 * selected ones stay blank. Selected lines stay selected; a caret stays where it was in its line, so typing goes on.
 */
export function prefixLines(
  { text, start, end }: TextSelection,
  prefix: (position: number) => string,
): TextSelection {
  const firstLine = start === 0 ? 0 : text.lastIndexOf('\n', start - 1) + 1;
  const endsAfterLine = end > start && text[end - 1] === '\n';
  const nextLine = text.indexOf('\n', endsAfterLine ? end - 1 : end);
  const lastLineEnd = nextLine < 0 ? text.length : nextLine;
  const lines = text.slice(firstLine, lastLineEnd).split('\n');
  let position = 0;
  const prefixed = lines
    .map((line) => {
      if (lines.length > 1 && line.trim() === '') {
        return line;
      }
      position += 1;
      return prefix(position) + line;
    })
    .join('\n');
  const changed = text.slice(0, firstLine) + prefixed + text.slice(lastLineEnd);
  if (start === end) {
    const caret = start + prefix(1).length;
    return { text: changed, start: caret, end: caret };
  }
  return { text: changed, start: firstLine, end: firstLine + prefixed.length };
}
