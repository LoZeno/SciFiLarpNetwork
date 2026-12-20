import { cleanup, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it } from 'vitest';
import { readContentBlocks } from '../../src/content/contentBlocks';
import { ContentDisplay } from '../../src/content/ContentDisplay';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';

const run = { text: 'Vex', isBold: false, isItalic: false, isCode: false };

/** Draws blocks as they arrive from the server. */
function draw(...blocks: readonly unknown[]) {
  return render(
    <LocaleProvider initialLocale="en">
      <ContentDisplay blocks={readContentBlocks(blocks)} />
    </LocaleProvider>,
  ).container;
}

function textBlock(values: Readonly<Record<string, unknown>> = {}) {
  return { type: 'text', indent: 0, headingLevel: 0, marker: '', inlines: [run], ...values };
}

describe('ContentDisplay', () => {
  afterEach(cleanup);

  it.each([
    ['isBold', 'strong'],
    ['isItalic', 'em'],
    ['isCode', 'code'],
  ])('draws a run with %s as %s', (emphasis, element) => {
    const page = draw(textBlock({ inlines: [{ ...run, [emphasis]: true }] }));

    expect(page.querySelector(element)?.textContent).toBe('Vex');
  });

  it.each([
    [1, 3],
    [2, 4],
    [6, 6],
  ])('draws heading level %i below the page headings, as level %i', (headingLevel, level) => {
    draw(textBlock({ headingLevel }));

    expect(screen.getByRole('heading', { level }).textContent).toBe('Vex');
  });

  it.each([
    ['text', 0],
    ['a heading', 2],
  ])('draws the marker of a list item that is %s', (_case, headingLevel) => {
    expect(draw(textBlock({ marker: '3.', headingLevel })).textContent).toBe('3. Vex');
  });

  it('indents a block', () => {
    const block = draw(textBlock({ indent: 2 })).querySelector<HTMLElement>('.content-block');

    expect(block?.style.getPropertyValue('--content-indent')).toBe('2');
  });

  it('draws a rule', () => {
    draw({ type: 'rule', indent: 0 });

    expect(screen.getByRole('separator')).toBeDefined();
  });

  it.each(['<img src=x onerror=alert(1)>', '[link](https://example.org)'])(
    'shows %s as text',
    (text) => {
      expect(draw(textBlock({ inlines: [{ ...run, text }] })).textContent).toBe(text);
    },
  );

  it('shows the text of a picture', () => {
    expect(
      draw({ type: 'media', indent: 0, mediaId: 'm-1', mediaKind: 'picture', mediaText: 'Dock' })
        .textContent,
    ).toBe('Dock');
  });

  it('explains a problem', () => {
    expect(
      draw({ type: 'problem', indent: 0, problemCode: 'errors.unknownMedia' }).textContent,
    ).toBe('A picture or video in the text is no longer in the media library.');
  });

  it.each([
    ['a block of an unknown type', { type: 'map', indent: 0 }],
    ['something that is no block', 'text'],
  ])('leaves out %s', (_case, block) => {
    expect(draw(block, textBlock()).textContent).toBe('Vex');
  });

  it('reads no blocks from something that is no list', () => {
    expect(readContentBlocks({})).toEqual([]);
  });
});
