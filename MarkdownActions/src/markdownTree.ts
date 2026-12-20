import { parser } from '@lezer/markdown';
import type { SyntaxNode } from '@lezer/common';

export interface Range {
  readonly start: number;
  readonly end: number;
}

/** A phrase emphasised with asterisks: `*` for italic, `**` for bold, and the asterisks that open and close it. */
export interface EmphasisPhrase {
  readonly marker: '*' | '**';
  readonly open: Range;
  readonly close: Range;
}

/** What the Markdown parser finds in a text that the toolbar must know about. */
export interface MarkdownMarks {
  readonly phrases: readonly EmphasisPhrase[];
  /** Code blocks, dividers and the underlines of headings, whose lines the toolbar leaves alone. */
  readonly untouchable: readonly Range[];
  readonly pictures: readonly Range[];
  /** Inline code with its backticks, where an asterisk would show as itself. */
  readonly code: readonly Range[];
}

const untouchableBlocks = new Set(['FencedCode', 'CodeBlock', 'HorizontalRule']);
const emphasisMarkers: Readonly<Record<string, '*' | '**'>> = {
  Emphasis: '*',
  StrongEmphasis: '**',
};

let lastText: string | null = null;
let lastMarks: MarkdownMarks = { phrases: [], untouchable: [], pictures: [], code: [] };

/** The marks of a text, read with `@lezer/markdown`; a button press asks for those of the same text many times. */
export function marksOf(text: string): MarkdownMarks {
  if (text !== lastText) {
    lastMarks = readMarks(text);
    lastText = text;
  }
  return lastMarks;
}

function readMarks(text: string): MarkdownMarks {
  const phrases: EmphasisPhrase[] = [];
  const untouchable: Range[] = [];
  const pictures: Range[] = [];
  const code: Range[] = [];
  parser.parse(text).iterate({
    enter: (node) => {
      const range = { start: node.from, end: node.to };
      const marker = emphasisMarkers[node.name];
      if (marker !== undefined) {
        const phrase = asteriskPhrase(text, node.node, marker);
        if (phrase !== null) {
          phrases.push(phrase);
        }
      } else if (untouchableBlocks.has(node.name) || isHeadingUnderline(node.node)) {
        untouchable.push(range);
        return false;
      } else if (node.name === 'Image') {
        pictures.push(range);
        return false;
      } else if (node.name === 'InlineCode') {
        code.push(range);
        return false;
      }
      return undefined;
    },
  });
  return { phrases, untouchable, pictures, code };
}

function asteriskPhrase(text: string, node: SyntaxNode, marker: '*' | '**'): EmphasisPhrase | null {
  const open = node.firstChild;
  const close = node.lastChild;
  if (open === null || close === null || open === close || text[open.from] !== '*') {
    return null;
  }
  return {
    marker,
    open: { start: open.from, end: open.to },
    close: { start: close.from, end: close.to },
  };
}

function isHeadingUnderline(node: SyntaxNode): boolean {
  return node.name === 'HeaderMark' && node.parent?.name.startsWith('SetextHeading') === true;
}
