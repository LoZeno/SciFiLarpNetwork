import { parser as markdownParser, type MarkdownParser } from '@lezer/markdown';

const lessThan = '<'.charCodeAt(0);

/** A web or mail address between `<` and `>`, as CommonMark defines it. */
const addressInBrackets = /^<(?:[a-z][a-z\d+.-]{1,31}:[^\s<>]*|[\w.!#$%&'*+/=?^`{|}~-]+@[\w.-]+)>/i;

/** The parser's rules for lines that end the paragraph above them, which its types leave out. */
interface ParagraphEnds {
  readonly endLeafBlock: readonly ((context: null, line: object) => boolean)[];
}

/** Turns off the rule that a tag at the start of a line ends the paragraph above it; `configure` cannot do that. */
function withoutTagsEndingParagraphs(parser: MarkdownParser): MarkdownParser {
  const tagLine = { next: lessThan, text: '<div>', pos: 0 };
  const { endLeafBlock } = parser as unknown as ParagraphEnds;
  return Object.assign(parser, {
    endLeafBlock: endLeafBlock.filter((endsParagraph) => !endsParagraph(null, tagLine)),
  });
}

/**
 * The Markdown parser with HTML turned off, so that tags are text, as they are for a renderer that allows no HTML. The
 * rule for tags also finds addresses in angle brackets, so one that finds only those takes its place.
 */
export const contentParser = withoutTagsEndingParagraphs(
  markdownParser.configure({
    remove: ['HTMLBlock'],
    parseInline: [
      {
        name: 'HTMLTag',
        parse(context, next, position) {
          const address =
            next === lessThan
              ? addressInBrackets.exec(context.slice(position, context.end))?.[0]
              : undefined;
          if (address === undefined) {
            return -1;
          }
          const end = position + address.length;
          return context.addElement(
            context.elt('Autolink', position, end, [
              context.elt('LinkMark', position, position + 1),
              context.elt('URL', position + 1, end - 1),
              context.elt('LinkMark', end - 1, end),
            ]),
          );
        },
      },
    ],
  }),
);
