import type { SyntaxNode } from '@lezer/common';
import { contentTree } from './contentTree';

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
  /** The lines with the address of a link or a picture elsewhere in the text, which a style would break. */
  readonly addresses: readonly Range[];
  /**
   * What a mark would break if it stood inside: pictures, inline code, escaped characters, entities, and the ends of
   * links and of phrases with underscores.
   */
  readonly atoms: readonly Atom[];
  /** The words between the ends of each link and of each phrase with underscores. */
  readonly wrappers: readonly Range[];
  /** Everything else it finds, such as links and phrases with underscores, which a press must leave as they are. */
  readonly others: readonly NamedRange[];
}

export interface NamedRange extends Range {
  readonly name: string;
}

export interface Atom extends Range {
  readonly kind: 'word' | 'picture' | 'filler' | 'wrapper';
}

const untouchableBlocks = new Set(['FencedCode', 'CodeBlock', 'HorizontalRule']);
const atomKinds: Readonly<Record<string, Atom['kind']>> = {
  Image: 'picture',
  InlineCode: 'word',
  Entity: 'word',
  Autolink: 'word',
  Escape: 'filler',
};
const emphasisMarkers: Readonly<Record<string, '*' | '**'>> = {
  Emphasis: '*',
  StrongEmphasis: '**',
};

const marksByText = new Map<string, MarkdownMarks>();

/** The marks of a text, read with `@lezer/markdown`; a button press asks for those of the same texts many times. */
export function marksOf(text: string): MarkdownMarks {
  const known = marksByText.get(text);
  if (known !== undefined) {
    return known;
  }
  const marks = readMarks(text);
  marksByText.set(text, marks);
  return marks;
}

/** Forgets the texts read during a press, which would otherwise stay in memory. */
export function forgetMarks(): void {
  marksByText.clear();
}

function readMarks(text: string): MarkdownMarks {
  const phrases: EmphasisPhrase[] = [];
  const untouchable: Range[] = [];
  const atoms: Atom[] = [];
  const wrappers: Range[] = [];
  const others: NamedRange[] = [];
  const { tree, addresses } = contentTree(text);
  tree.iterate({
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
      const words = wrappedWords(node.node);
      if (words !== null) {
        wrappers.push(words);
        atoms.push(
          { start: node.from, end: words.start, kind: 'wrapper' },
          { start: words.end, end: node.to, kind: 'wrapper' },
        );
      }
      return undefined;
    },
  });
  atoms.sort((one, other) => one.start - other.start);
  return {
    phrases,
    untouchable,
    addresses: addresses.map(({ from, to }) => ({ start: from, end: to })),
    atoms,
    wrappers,
    others,
  };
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

/** The words between the ends of a link, whose last end holds the address, or of a phrase with underscores. */
function wrappedWords(node: SyntaxNode): Range | null {
  const isLink = node.name === 'Link';
  if (!isLink && emphasisMarkers[node.name] === undefined) {
    return null;
  }
  const [open, close] = node.getChildren(isLink ? 'LinkMark' : 'EmphasisMark');
  return open === undefined || close === undefined ? null : { start: open.to, end: close.from };
}

function isHeadingUnderline(node: SyntaxNode): boolean {
  return node.name === 'HeaderMark' && node.parent?.name.startsWith('SetextHeading') === true;
}
