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

  it('insets the fill layer by the edge width inside the clip', () => {
    const fill = rulesOf(hud).find((rule) => rule.selector.includes('.button::before'));

    expect(fill?.body).toMatch(/inset:\s*var\(--edge\)/);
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
