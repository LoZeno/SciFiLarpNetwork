import type { CSSProperties, ReactNode } from 'react';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import type { ContentBlock, ContentInline } from './contentBlocks';

const headingTags = ['h3', 'h4', 'h5', 'h6'] as const;

/**
 * Draws a formatted text from the server's block tree. Every character reaches the page as text, so raw HTML and links
 * in what another player wrote do nothing (WEBFORM-34).
 */
export function ContentDisplay({ blocks }: { readonly blocks: readonly ContentBlock[] }) {
  return (
    <div className="content-display">
      {blocks.map((block, index) => (
        <div
          key={index}
          className="content-block"
          style={{ '--content-indent': block.indent } as CSSProperties}
        >
          <Block block={block} />
        </div>
      ))}
    </div>
  );
}

function Block({ block }: { readonly block: ContentBlock }) {
  const { t } = useLocale();
  switch (block.type) {
    case 'text':
      return <TextBlock block={block} />;
    case 'rule':
      return <hr />;
    case 'media':
      return <p className="content-media">{block.text}</p>;
    case 'problem':
      return <p className="content-media">{t(errorMessageKey(block.code))}</p>;
  }
}

function TextBlock({ block }: { readonly block: Extract<ContentBlock, { type: 'text' }> }) {
  const runs = block.inlines.map((inline, index) => <Run key={index} inline={inline} />);
  const marker = block.marker !== '' && <span className="content-marker">{block.marker} </span>;
  if (block.headingLevel > 0) {
    const Heading = headingTags[Math.min(block.headingLevel, headingTags.length) - 1] ?? 'h6';
    return (
      <Heading className="content-heading">
        {marker}
        {runs}
      </Heading>
    );
  }

  return (
    <p className="content-text">
      {marker}
      <span>{runs}</span>
    </p>
  );
}

function Run({ inline }: { readonly inline: ContentInline }) {
  let run: ReactNode = inline.text;
  if (inline.isCode) {
    run = <code>{run}</code>;
  }
  if (inline.isItalic) {
    run = <em>{run}</em>;
  }
  return inline.isBold ? <strong>{run}</strong> : run;
}
