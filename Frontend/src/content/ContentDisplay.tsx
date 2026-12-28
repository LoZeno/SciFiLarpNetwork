import type { CSSProperties, ReactNode } from 'react';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import type { ContentBlock, ContentInline } from './contentBlocks';
import { scrambled, useDecoding } from './decoding';

const headingTags = ['h3', 'h4', 'h5', 'h6'] as const;

/**
 * Draws a formatted text from the server's block tree. Every character reaches the page as text, so raw HTML and links
 * in what another player wrote do nothing (WEBFORM-34).
 * @param isDecoding Whether the text first shows as scrambled signs, only to the eye: screen readers get the real one
 * at once. Read when the display is first drawn.
 */
export function ContentDisplay({
  blocks,
  mediaAddress = () => null,
  isDecoding = false,
}: {
  readonly blocks: readonly ContentBlock[];
  /** Where the browser loads a picture or video; `null` shows its text instead. */
  readonly mediaAddress?: (mediaId: string) => string | null;
  readonly isDecoding?: boolean;
}) {
  const decoded = useDecoding(isDecoding);
  return (
    <div className="content-display">
      {blocks.map((block, index) => (
        <div
          key={index}
          className={
            decoded !== null && block.type === 'text'
              ? 'content-block content-block-decoding'
              : 'content-block'
          }
          style={{ '--content-indent': block.indent } as CSSProperties}
        >
          <Block block={block} mediaAddress={mediaAddress} />
          {decoded !== null && block.type === 'text' && (
            <div className="content-signs" aria-hidden="true">
              <TextBlock block={scrambled(block, decoded)} />
            </div>
          )}
        </div>
      ))}
    </div>
  );
}

function Block({
  block,
  mediaAddress,
}: {
  readonly block: ContentBlock;
  readonly mediaAddress: (mediaId: string) => string | null;
}) {
  const { t } = useLocale();
  switch (block.type) {
    case 'text':
      return <TextBlock block={block} />;
    case 'rule':
      return <hr />;
    case 'media':
      return <MediaBlock block={block} address={mediaAddress(block.mediaId)} />;
    case 'problem':
      return <p className="content-media">{t(errorMessageKey(block.code))}</p>;
  }
}

/** A video plays only when the player starts it, unless it was placed to start by itself. */
function MediaBlock({
  block,
  address,
}: {
  readonly block: Extract<ContentBlock, { type: 'media' }>;
  readonly address: string | null;
}) {
  if (address === null) {
    return <p className="content-media">{block.text}</p>;
  }
  if (block.kind === 'picture') {
    return <img className="content-picture" src={address} alt={block.text} />;
  }

  const autoPlay = block.videoOptions.includes('autoplay');
  return (
    <video
      className="content-video"
      src={address}
      aria-label={block.text}
      autoPlay={autoPlay}
      muted={autoPlay}
      loop={block.videoOptions.includes('loop')}
      controls={!autoPlay || block.videoOptions.includes('controls')}
      playsInline
    />
  );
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
