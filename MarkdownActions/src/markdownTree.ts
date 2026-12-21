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
  /** What a mark would break if it stood inside: pictures, inline code, escaped characters and entities. */
  readonly atoms: readonly Atom[];
  /** Everything else it finds, such as links and phrases with underscores, which a press must leave as they are. */
  readonly others: readonly NamedRange[];
}

export interface NamedRange extends Range {
  readonly name: string;
}

export interface Atom extends Range {
  readonly kind: 'word' | 'picture' | 'filler';
}

const untouchableBlocks = new Set(['FencedCode', 'CodeBlock', 'HorizontalRule']);
const atomKinds: Readonly<Record<string, Atom['kind']>> = {
  Image: 'picture',
  InlineCode: 'word',
  Entity: 'word',
  Escape: 'filler',
};
const emphasisMarkers: Readonly<Record<string, '*' | '**'>> = {
  Emphasis: '*',
  StrongEmphasis: '**',
};

let lastText: string | null = null;
let lastMarks: MarkdownMarks = { phrases: [], untouchable: [], atoms: [], others: [] };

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
  const atoms: Atom[] = [];
  const others: NamedRange[] = [];
  parser.parse(text).iterate({
    enter: (node) => {
      const range = { start: node.from, end: node.to };
      const marker = emphasisMarkers[node.name];
      const atomKind = atomKinds[node.name];
      const phrase = marker === undefined ? null : asteriskPhrase(text, node.node, marker);
      if (phrase !== null) {
        phrases.push(phrase);
        return undefined;
      }
      if (node.name !== 'EmphasisMark') {
        others.push({ ...range, name: node.name });
      }
      if (untouchableBlocks.has(node.name) || isHeadingUnderline(node.node)) {
        untouchable.push(range);
        return false;
      }
      if (atomKind !== undefined) {
        atoms.push({ ...range, kind: atomKind });
        return false;
      }
      return undefined;
    },
  });
  return { phrases, untouchable, atoms, others };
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
