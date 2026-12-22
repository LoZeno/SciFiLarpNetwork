/** The server's block tree of a content Markdown text. The client draws it and never reads Markdown itself. */
export type ContentBlock =
  | {
      readonly type: 'text';
      readonly indent: number;
      /** 1 to 6 for a heading, 0 for other text. */
      readonly headingLevel: number;
      /** The bullet or number of a list item; empty outside lists. */
      readonly marker: string;
      readonly inlines: readonly ContentInline[];
    }
  | { readonly type: 'rule'; readonly indent: number }
  | {
      readonly type: 'media';
      readonly indent: number;
      readonly text: string;
      readonly mediaId: string;
      readonly kind: 'picture' | 'video';
      /** The video options placed with it, such as `autoplay`; none for a picture. */
      readonly videoOptions: readonly string[];
    }
  | { readonly type: 'problem'; readonly indent: number; readonly code: string };

export interface ContentInline {
  readonly text: string;
  readonly isBold: boolean;
  readonly isItalic: boolean;
  readonly isCode: boolean;
}

/** Reads the blocks of a Siren property; a block this client does not know is left out. */
export function readContentBlocks(value: unknown): readonly ContentBlock[] {
  return Array.isArray(value) ? value.map(readBlock).filter((block) => block !== null) : [];
}

function readBlock(value: unknown): ContentBlock | null {
  if (!isRecord(value)) {
    return null;
  }

  const indent = typeof value.indent === 'number' ? value.indent : 0;
  switch (value.type) {
    case 'text':
      return {
        type: 'text',
        indent,
        headingLevel: typeof value.headingLevel === 'number' ? value.headingLevel : 0,
        marker: textOf(value.marker),
        inlines: Array.isArray(value.inlines) ? value.inlines.filter(isRecord).map(readInline) : [],
      };
    case 'rule':
      return { type: 'rule', indent };
    case 'media':
      return {
        type: 'media',
        indent,
        text: textOf(value.mediaText),
        mediaId: textOf(value.mediaId),
        kind: value.mediaKind === 'video' ? 'video' : 'picture',
        videoOptions: Array.isArray(value.videoOptions)
          ? value.videoOptions.filter((option) => typeof option === 'string')
          : [],
      };
    case 'problem':
      return { type: 'problem', indent, code: textOf(value.problemCode) };
    default:
      return null;
  }
}

function readInline(value: Readonly<Record<string, unknown>>): ContentInline {
  return {
    text: textOf(value.text),
    isBold: value.isBold === true,
    isItalic: value.isItalic === true,
    isCode: value.isCode === true,
  };
}

function textOf(value: unknown): string {
  return typeof value === 'string' ? value : '';
}

function isRecord(value: unknown): value is Readonly<Record<string, unknown>> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}
