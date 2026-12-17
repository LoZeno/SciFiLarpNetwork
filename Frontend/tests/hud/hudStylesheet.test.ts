import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';

/** jsdom neither applies stylesheets nor draws clip-path, so these tests read the stylesheet text (SPEC-53). */
const stylesheets = ['../../src/styles/hud.css', '../../src/styles.css'].map((path) =>
  readFileSync(new URL(path, import.meta.url), 'utf8'),
);
const hud = stylesheets[0] ?? '';

interface Rule {
  readonly selector: string;
  readonly body: string;
}

function rulesOf(css: string): Rule[] {
  const withoutComments = css.replace(/\/\*[\s\S]*?\*\//g, '');
  return [...withoutComments.matchAll(/([^{}]+)\{([^{}]*)\}/g)].map((match) => ({
    selector: (match[1] ?? '').trim(),
    body: match[2] ?? '',
  }));
}

const allRules = stylesheets.flatMap(rulesOf);

/**
 * Class-level specificity of one simple selector list, as a single number (classes and pseudo-classes count 10,
 * element names 1). `:is()` counts its most specific argument, as browsers do.
 */
function specificity(selector: string): number {
  const withoutIs = selector.replace(/:is\(([^)]*)\)/g, (_, list: string) => {
    const strongest = list
      .split(',')
      .map((part) => part.trim())
      .reduce((best, part) => (specificity(part) > specificity(best) ? part : best), '');
    return ` ${strongest}`;
  });
  const classes = withoutIs.match(/[.:][\w-]+/g)?.length ?? 0;
  const elements = withoutIs.match(/(^|[\s>+~])[a-z][\w-]*/gi)?.length ?? 0;
  return classes * 10 + elements;
}

describe('HUD stylesheet', () => {
  it('draws keyboard focus on cut-corner buttons with the focus colour', () => {
    const focus = rulesOf(hud).find((rule) => rule.selector.includes('.button:focus-visible'));

    expect(focus?.body).toMatch(/--frame-line:\s*var\(--hud-focus\)/);
  });

  it('grows the focused edge inward from 1 to 3 pixels', () => {
    const edges = rulesOf(hud)
      .filter((rule) => /\.button(?![-\w])/.test(rule.selector))
      .map((rule) => /--edge:\s*(\d+px)/.exec(rule.body)?.[1])
      .filter((edge) => edge !== undefined);

    expect(edges).toEqual(['1px', '3px']);
  });

  it('draws every edge as a hollow ring, so a see-through fill shows the page and not the edge colour', () => {
    const solidEdges = rulesOf(hud).filter(
      (rule) => rule.selector.includes('::before') && !/polygon\(\s*evenodd/.test(rule.body),
    );

    expect(solidEdges).toEqual([]);
  });

  it('takes the ring thickness from the edge width', () => {
    const frame = rulesOf(hud).find((rule) => rule.selector.startsWith('.hud-cut,'));

    expect(frame?.body).toMatch(/--ring-far:\s*calc\(100% - var\(--edge\)\)/);
  });

  it.each([
    ['panel', /^\.hud-cut,\s*\.button$/, '--hud-panel-box'],
    ['title tab', /^\.hud-tab$/, '--hud-side-panel-box'],
    ['inset', /^\.hud-inset$/, '--hud-inset-box'],
    ['loose message', /^\.hud-status,\s*\.loading-panel$/, '--hud-message-box'],
    [
      'message inside a panel',
      /^\.hud-panel :is\(\.hud-status, \.loading-panel\)$/,
      '--hud-panel-box',
    ],
  ])('fills the %s with its see-through palette colour', (_name, selector, role) => {
    const box = rulesOf(hud).find((rule) => selector.test(rule.selector));

    expect(box?.body).toContain(`--frame-fill: var(${role});`);
  });

  it.each([
    ['.button', '--hud-button'],
    ['.button:not(:disabled):hover', '--hud-hover'],
    ['.button:not(:disabled):active', '--hud-pressed'],
    ['.button:disabled', '--hud-disabled-fill'],
    ['.button-primary', '--hud-main'],
    ['.button-primary:not(:disabled):hover', '--hud-main-hover'],
    ['.button-primary:not(:disabled):active', '--hud-main-pressed'],
    ['.hud-field', '--hud-inset'],
    ['.hud-field:has(:disabled)', '--hud-disabled-fill'],
    ['.hud-main-frame', '--hud-main'],
  ])('keeps the %s fill opaque', (selector, role) => {
    const control = rulesOf(hud).find((rule) => rule.selector === selector);

    expect(control?.body).toContain(`--frame-fill: var(${role});`);
  });

  it('mixes no colours in the browser, because old tablet browsers would draw no fill at all', () => {
    expect(allRules.filter((rule) => rule.body.includes('color-mix'))).toEqual([]);
  });

  it('never fades a disabled control with opacity', () => {
    const faded = allRules.filter(
      (rule) => rule.selector.includes(':disabled') && /opacity/.test(rule.body),
    );

    expect(faded).toEqual([]);
  });

  it('glows only on hover and keyboard focus', () => {
    const glowing = rulesOf(hud)
      .filter((rule) => /filter:\s*drop-shadow/.test(rule.body))
      .flatMap((rule) => rule.selector.split(','))
      .filter((selector) => !/:hover|:focus-visible/.test(selector));

    expect(glowing).toEqual([]);
  });

  it('glows a focused link that is its own glow wrapper, such as a network tile', () => {
    const glowing = rulesOf(hud)
      .filter((rule) => /filter:\s*drop-shadow/.test(rule.body))
      .flatMap((rule) => rule.selector.split(',').map((selector) => selector.trim()));

    expect(glowing).toContain('.hud-glow:focus-visible');
  });

  it('colours a status word heading with a rule that outranks the frame heading rule', () => {
    const headingRule = rulesOf(hud).find((rule) => rule.selector === '.hud-frame :is(h1, h2, h3)');
    const wordRule = rulesOf(hud).find(
      (rule) =>
        rule.selector.includes('.hud-status-word') &&
        /color:\s*var\(--status-colour\)/.test(rule.body),
    );

    expect(specificity(wordRule?.selector ?? '')).toBeGreaterThan(
      specificity(headingRule?.selector ?? ''),
    );
  });

  it('marks an error with a striped edge in the error colour, so it stands out in the red theme too', () => {
    const stripe = rulesOf(hud).find((rule) => rule.selector === '.hud-status-error::after');

    expect(stripe?.body).toMatch(/repeating-linear-gradient\([^)]*var\(--status-error\)/);
  });

  it('moves nothing, so reduced motion has nothing to stop', () => {
    expect(hud).not.toMatch(/transition|animation/);
  });

  it('defines no root property from a palette role, which would freeze it to Blue inside other themes', () => {
    const frozen = allRules.filter(
      (rule) => /(^|,)\s*:root\b/.test(rule.selector) && /--[\w-]+:\s*var\(--hud-/.test(rule.body),
    );

    expect(frozen).toEqual([]);
  });

  it('takes every colour from the palette', () => {
    expect(rulesOf(hud).filter((rule) => /#[0-9a-f]{3,6}\b|rgb\(/i.test(rule.body))).toEqual([]);
  });
});
