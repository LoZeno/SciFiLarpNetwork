import type { SyntaxNode, Tree } from '@lezer/common';
import { contentParser } from './contentParser';

/** A text as Markdown reads it. */
export interface ContentTree {
  readonly tree: Tree;
  /** The lines such as `[label]: address` that a link or a picture uses, which a reader does not see. */
  readonly addresses: readonly { readonly from: number; readonly to: number }[];
}

/** Keeps a text made to need a pass for every line from costing the square of its length. */
const mostPasses = 10;

/**
 * Reads a text. A line such as `[Kira]: Yes.`, which Markdown hides as the address of a link, is words unless a picture
 * or a `[text][label]` link uses it. Such a line is read with another character for its colon, so that nothing else in
 * the text moves; that can make a line below it an address, so this repeats until each one left is used.
 */
export function contentTree(text: string): ContentTree {
  let shown = text;
  let tree = contentParser.parse(shown);
  const addresses = new Map<number, { readonly from: number; readonly to: number }>();
  for (let pass = 0; pass < mostPasses; pass += 1) {
    const { used, unused } = definitionsIn(tree, text);
    for (const { from, to } of used) {
      addresses.set(from, { from, to });
    }
    if (unused.length === 0) {
      break;
    }
    shown = withoutColons(shown, unused);
    tree = contentParser.parse(shown);
  }
  return { tree, addresses: [...addresses.values()] };
}

function withoutColons(text: string, definitions: readonly SyntaxNode[]): string {
  let copied = 0;
  let result = '';
  for (const definition of definitions) {
    const colon = definition.getChild('LinkMark')?.from ?? definition.from;
    result += `${text.slice(copied, colon)};`;
    copied = colon + 1;
  }
  return result + text.slice(copied);
}

interface Definitions {
  readonly used: readonly SyntaxNode[];
  readonly unused: readonly SyntaxNode[];
}

/** The lines read as addresses, and whether a link or a picture uses them; of those with one label the first counts. */
function definitionsIn(tree: Tree, text: string): Definitions {
  const definitions: SyntaxNode[] = [];
  const wanted = new Set<string>();
  tree.iterate({
    enter: ({ name, node }) => {
      if (name === 'LinkReference') {
        definitions.push(node);
        return false;
      }
      const label = name === 'Link' || name === 'Image' ? labelUsedBy(node, text) : null;
      if (label !== null) {
        wanted.add(label);
      }
      return undefined;
    },
  });
  const used: SyntaxNode[] = [];
  const unused: SyntaxNode[] = [];
  for (const definition of definitions) {
    const label = definition.getChild('LinkLabel');
    const isUsed = label !== null && wanted.delete(labelIn(text, label.from + 1, label.to - 1));
    (isUsed ? used : unused).push(definition);
  }
  return { used, unused };
}

/** The label a link or a picture takes its address from; a link of only `[label]` counts as words. */
function labelUsedBy(node: SyntaxNode, text: string): string | null {
  const [open, close] = node.getChildren('LinkMark');
  const label = node.getChild('LinkLabel');
  if (open === undefined || close === undefined || node.getChild('URL') !== null) {
    return null;
  }
  if (label !== null && label.to - label.from > 2) {
    return labelIn(text, label.from + 1, label.to - 1);
  }
  return label !== null || node.name === 'Image' ? labelIn(text, open.to, close.from) : null;
}

/** Labels are the same when they differ only in capitals and in how many spaces they have. */
function labelIn(text: string, from: number, to: number): string {
  return text.slice(from, to).trim().replace(/\s+/g, ' ').toLowerCase();
}
