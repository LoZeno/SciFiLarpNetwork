import type { SyntaxNode, Tree } from '@lezer/common';
import { contentParser } from './contentParser';

/** A part of a text, as the parser gives it. */
interface Part {
  readonly from: number;
  readonly to: number;
}

/** A text as Markdown reads it. */
export interface ContentTree {
  readonly tree: Tree;
  /** The lines such as `[label]: address` that a link or a picture uses, which a reader does not see. */
  readonly addresses: readonly Part[];
}

/** Keeps a text made to need a pass for every line from costing the square of its length. */
const mostPasses = 10;

/**
 * Reads a text. The parser takes any `[words]` for a link, and a line such as `[Kira]: Yes.` for a hidden address. Here
 * brackets are a link or a picture only when they have an address, and such a line is words unless a picture or a
 * `[text][label]` link uses it. Other brackets are read as `(` and `)`, so that nothing else in the text moves. That can
 * make a link or an address of what is around or below them, so this repeats until only real ones are left.
 */
export function contentTree(text: string): ContentTree {
  let shown = text;
  let tree = contentParser.parse(shown);
  const addresses = new Map<string, Part>();
  for (let pass = 0; pass < mostPasses; pass += 1) {
    const { definitions, links } = bracketsIn(tree, text);
    addUsed(addresses, definitions, links);
    const words = [
      ...definitions.filter(({ label, part }) => addresses.get(label)?.from !== part.from),
      ...links.filter(({ label }) => !addresses.has(label)),
    ];
    if (words.length === 0) {
      break;
    }
    shown = withParentheses(shown, words);
    tree = contentParser.parse(shown);
  }
  return { tree, addresses: [...addresses.values()] };
}

/** Something in brackets, with the label it has or takes its address from. */
interface Bracketed {
  readonly part: Part;
  readonly open: number;
  readonly close: number;
  readonly label: string;
}

interface BracketedLink extends Bracketed {
  /** A link of only `[label]` does not make the server hide the line with its address. */
  readonly isShortcut: boolean;
}

interface Brackets {
  readonly definitions: readonly Bracketed[];
  /** The links and pictures without an address of their own. */
  readonly links: readonly BracketedLink[];
}

function bracketsIn(tree: Tree, text: string): Brackets {
  const definitions: Bracketed[] = [];
  const links: BracketedLink[] = [];
  tree.iterate({
    enter: ({ name, node }) => {
      if (name === 'LinkReference') {
        const { from, to } = node.getChild('LinkLabel') ?? node;
        const part = { from: node.from, to: node.to };
        definitions.push({ part, open: from, close: to - 1, label: labelIn(text, from, to) });
        return false;
      }
      const link = name === 'Link' || name === 'Image' ? linkWithoutAddress(node, text) : null;
      if (link !== null) {
        links.push(link);
      }
      return undefined;
    },
  });
  return { definitions, links };
}

function linkWithoutAddress(node: SyntaxNode, text: string): BracketedLink | null {
  const marks = node.getChildren('LinkMark');
  const [opening, closing] = marks;
  // An address in brackets has marks of its own, also when it is empty.
  if (opening === undefined || closing === undefined || marks.length > 2) {
    return null;
  }
  const open = opening.to - 1;
  const close = closing.from;
  const own = node.getChild('LinkLabel');
  const isNamed = own !== null && own.to - own.from > 2;
  return {
    part: { from: node.from, to: node.to },
    open,
    close,
    label: isNamed ? labelIn(text, own.from, own.to) : labelIn(text, open, close + 1),
    isShortcut: own === null && node.name === 'Link',
  };
}

/** Adds the addresses that a picture or a `[text][label]` link uses; of those with the same label the first counts. */
function addUsed(
  addresses: Map<string, Part>,
  definitions: readonly Bracketed[],
  links: readonly BracketedLink[],
): void {
  const wanted = new Set(links.filter(({ isShortcut }) => !isShortcut).map(({ label }) => label));
  for (const { label, part } of definitions) {
    if (wanted.has(label) && !addresses.has(label)) {
      addresses.set(label, part);
    }
  }
}

function withParentheses(text: string, words: readonly Bracketed[]): string {
  const characters = text.split('');
  for (const { open, close } of words) {
    characters[open] = '(';
    characters[close] = ')';
  }
  return characters.join('');
}

/** The label between two brackets; labels are the same when they differ only in capitals and in how many spaces. */
function labelIn(text: string, from: number, to: number): string {
  return text
    .slice(from + 1, to - 1)
    .trim()
    .replace(/\s+/g, ' ')
    .toLowerCase();
}
