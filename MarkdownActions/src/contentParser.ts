import { parser as markdownParser } from '@lezer/markdown';

const lessThan = '<'.charCodeAt(0);

/** A web or mail address between `<` and `>`, as CommonMark defines it. */
const addressInBrackets = /^<(?:[a-z][a-z\d+.-]{1,31}:[^\s<>]*|[\w.!#$%&'*+/=?^`{|}~-]+@[\w.-]+)>/i;

/**
 * The Markdown parser with HTML turned off, so that tags are text, as they are for a renderer that allows no HTML. The
 * rule for tags also finds addresses in angle brackets, so one that finds only those takes its place.
 */
export const contentParser = markdownParser.configure({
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
});
