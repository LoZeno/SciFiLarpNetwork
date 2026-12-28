import { act, cleanup, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { ContentBlock } from '../../src/content/contentBlocks';
import { ContentDisplay } from '../../src/content/ContentDisplay';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import { removeAnimations, stubAnimations } from '../signedIn/openSignedIn';

const text = 'The engine is cold and nobody knows why.';

const blocks: readonly ContentBlock[] = [
  {
    type: 'text',
    indent: 0,
    headingLevel: 0,
    marker: '',
    inlines: [{ text, isBold: false, isItalic: false, isCode: false }],
  },
];

function draw(isDecoding = true) {
  return render(
    <LocaleProvider initialLocale="en">
      <ContentDisplay blocks={blocks} isDecoding={isDecoding} />
    </LocaleProvider>,
  ).container;
}

/** What the eye sees over the real text; `null` when nothing covers it. */
function signs() {
  return document.querySelector('.content-signs')?.textContent ?? null;
}

async function pass(ms: number) {
  await act(() => vi.advanceTimersByTimeAsync(ms));
}

describe('Decoding effect (SPEC-37)', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    stubAnimations();
  });

  afterEach(() => {
    cleanup();
    removeAnimations();
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  it('first covers the text with as many signs and the same spaces', () => {
    draw();

    expect(signs()).toMatch(new RegExp(`^${text.replace(/\S/g, '\\S')}$`));
  });

  it('shows none of the text at first', () => {
    draw();

    expect(signs()).not.toContain('engine');
  });

  it('decodes the text from its start', async () => {
    draw();
    await pass(1_000);

    expect(signs()?.startsWith('The engine')).toBe(true);
  });

  it('ends with only the real text', async () => {
    draw();
    await pass(2_000);

    expect(signs()).toBeNull();
  });

  it('gives screen readers the real text at once', () => {
    draw();

    expect(screen.getByText(text).closest('[aria-hidden]')).toBeNull();
  });

  it('hides the signs from screen readers', () => {
    draw();

    expect(document.querySelector('.content-signs')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('does not play with reduced motion', () => {
    stubAnimations({ reducedMotion: true });
    draw();

    expect(signs()).toBeNull();
  });

  it('does not play for any other text', () => {
    draw(false);

    expect(signs()).toBeNull();
  });
});
