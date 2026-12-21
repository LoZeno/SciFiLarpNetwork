import { contentTree } from './contentTree';

/** A letter or digit a reader sees, and whether it is shown bold and italic. */
export interface StyledLetter {
  readonly letter: string;
  readonly bold: boolean;
  readonly italic: boolean;
}

/** A bold or italic phrase and the letters and digits a reader sees in it. */
export interface EmphasisReading {
  readonly bold: boolean;
  readonly letters: string;
}

const hiddenNodes = new Set([
  'URL',
  'FencedCode',
  'CodeBlock',
  'LinkLabel',
  'HTMLBlock',
  'ListMark',
]);
const letterOrDigit = /[\p{L}\p{N}]/u;

interface Reading {
  readonly hidden: ReadonlySet<number>;
  readonly phrases: readonly {
    readonly bold: boolean;
    readonly from: number;
    readonly to: number;
  }[];
}

function read(text: string): Reading {
  const hidden = new Set<number>();
  const phrases: { bold: boolean; from: number; to: number }[] = [];
  const hide = ({ from, to }: { readonly from: number; readonly to: number }) => {
    for (let position = from; position < to; position += 1) {
      hidden.add(position);
    }
  };
  const { tree, addresses } = contentTree(text);
  addresses.forEach(hide);
  tree.iterate({
    enter: (node) => {
      if (node.name === 'StrongEmphasis' || node.name === 'Emphasis') {
        phrases.push({ bold: node.name === 'StrongEmphasis', from: node.from, to: node.to });
      } else if (hiddenNodes.has(node.name)) {
        hide(node);
      }
    },
  });
  return { hidden, phrases };
}

function isShownLetter(text: string, position: number, { hidden }: Reading): boolean {
  return letterOrDigit.test(text.charAt(position)) && !hidden.has(position);
}

/**
 * Every bold or italic phrase of a Markdown text, outer ones first, with the letters and digits a reader sees in it, as
 * the toolbar's parser reads them. Hosts compare it with what their own Markdown renderer shows.
 */
export function readEmphasis(text: string): readonly EmphasisReading[] {
  const reading = read(text);
  return reading.phrases.map(({ bold, from, to }) => {
    let letters = '';
    for (let position = from; position < to; position += 1) {
      letters += isShownLetter(text, position, reading) ? text.charAt(position) : '';
    }
    return { bold, letters };
  });
}

/** The letters and digits a reader sees, outside code blocks, addresses and list numbers, with their styles. */
export function lettersIn(text: string): readonly (StyledLetter & { readonly position: number })[] {
  const reading = read(text);
  const letters: (StyledLetter & { readonly position: number })[] = [];
  for (let position = 0; position < text.length; position += 1) {
    if (isShownLetter(text, position, reading)) {
      const within = reading.phrases.filter(({ from, to }) => position >= from && position < to);
      letters.push({
        letter: text.charAt(position),
        bold: within.some((phrase) => phrase.bold),
        italic: within.some((phrase) => !phrase.bold),
        position,
      });
    }
  }
  return letters;
}
