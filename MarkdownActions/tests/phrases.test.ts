import { describe, expect, it } from 'vitest';
import { contentOf } from '../src/content';
import { joinedWithAll, plansWith } from '../src/phrases';

const spansOf = (count: number, first: number) =>
  Array.from({ length: count }, (_, index) => ({
    start: index * 10 + first,
    end: index * 10 + first + 2,
  }));

/** The items, counting how often one of them is read. */
function counted<T>(items: readonly T[]) {
  const reads = { count: 0 };
  const counting = new Proxy(items, {
    get(target, key, receiver) {
      reads.count += 1;
      return Reflect.get(target, key, receiver) as unknown;
    },
  });
  return { counting, reads };
}

describe('joinedWithAll', () => {
  it('joins an added span with the phrases beside it, and leaves the others as they are', () => {
    const { units } = contentOf('ab cd ef\ngh ij');

    expect(
      joinedWithAll(
        units,
        [
          { start: 0, end: 2 },
          { start: 6, end: 8 },
          { start: 9, end: 11 },
          { start: 12, end: 14 },
        ],
        [{ start: 3, end: 5 }],
      ),
    ).toEqual([
      { start: 0, end: 8 },
      { start: 9, end: 11 },
      { start: 12, end: 14 },
    ]);
  });

  it('looks at each unit only a few times when hundreds of spans join hundreds of phrases', () => {
    const { units } = contentOf('ab cd efg\n'.repeat(500));
    const { counting, reads } = counted(units);

    joinedWithAll(counting, spansOf(500, 3), spansOf(500, 0));

    expect(reads.count).toBeLessThan(2 * units.length);
  });
});

describe('plansWith', () => {
  it('looks at each link only a few times when hundreds of lines with a link get a style', () => {
    const content = contentOf('[ab](c) cd\n'.repeat(500));
    const lines = Array.from({ length: 500 }, (_, index) => ({
      start: index * 8,
      end: index * 8 + 7,
    }));
    const { counting, reads } = counted(content.wrappers);

    plansWith({ ...content, wrappers: counting }, '**', lines);

    expect(reads.count).toBeLessThan(100 * content.wrappers.length);
  });
});
