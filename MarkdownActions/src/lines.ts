import { marksOf, type Range } from './markdownTree';

/** The list, quote and heading markers at the start of a line, with the spaces around them. */
const lineMarkers = /^\s*(?:(?:>|(?:[-*+]|#{1,6}|\d{1,9}[.)]) )\s*)*/;

export function lengthOfLineMarkers(line: string): number {
  return lineMarkers.exec(line)?.[0].length ?? 0;
}

export function startOfLine(text: string, position: number): number {
  return position === 0 ? 0 : text.lastIndexOf('\n', position - 1) + 1;
}

/** The lines without their markers, leaving out dividers, code blocks and the underlines of headings. */
export function wordLines(text: string): readonly Range[] {
  const { untouchable } = marksOf(text);
  const lines: Range[] = [];
  let lineStart = 0;
  for (const line of text.split('\n')) {
    const wordsStart = lineStart + lengthOfLineMarkers(line);
    if (!untouchable.some((block) => block.start <= wordsStart && wordsStart < block.end)) {
      lines.push({ start: wordsStart, end: lineStart + line.length });
    }
    lineStart += line.length + 1;
  }
  return lines;
}
