import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';

const paths = [
  '../../src/styles/signedIn.css',
  '../../src/styles/hud.css',
  '../../src/styles/motion.css',
];
const css = paths
  .map((path) => readFileSync(new URL(path, import.meta.url), 'utf8'))
  .join('\n')
  .replace(/\/\*[\s\S]*?\*\//g, '');

/** The property names in every `@keyframes` block. */
function animatedProperties(): Set<string> {
  const blocks = css.match(/@keyframes [\w-]+ \{(?:[^{}]*\{[^{}]*\})+\s*\}/g) ?? [];
  return new Set(
    blocks.flatMap((block) => [...block.matchAll(/^\s+([\w-]+):/gm)].map((match) => match[1]!)),
  );
}

function transitionedProperties(): Set<string> {
  const values = [...css.matchAll(/transition:([^;]+);/g)].map((match) => match[1]!);
  return new Set(
    values.flatMap((value) => value.split(',').map((part) => part.trim().split(/\s+/)[0]!)),
  );
}

function reducedMotionRules(): string {
  return css.slice(css.indexOf('@media (prefers-reduced-motion: reduce)'));
}

describe('Animation styles (SPEC-58)', () => {
  it('animates only properties that low-cost tablets can keep up with', () => {
    expect([...animatedProperties()].sort()).toEqual(['clip-path', 'opacity', 'transform']);
  });

  it('fades only what dims, rolls and sweeps', () => {
    expect([...transitionedProperties()].sort()).toEqual([
      'clip-path',
      'filter',
      'opacity',
      'transform',
      'visibility',
    ]);
  });

  it.each(['.hud-ticks::after', '.button::after'])('hides %s with reduced motion', (selector) => {
    expect(reducedMotionRules()).toContain(selector);
  });

  it('takes every colour from the palette', () => {
    expect(css).not.toMatch(/#[0-9a-f]{3,6}\b|rgb\(/i);
  });
});
