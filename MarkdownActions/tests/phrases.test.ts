import { describe, expect, it } from 'vitest';
import { contentOf, type Units } from '../src/content';
import { joinedWithAll } from '../src/phrases';

const spansOf = (count: number, first: number) =>
  Array.from({ length: count }, (_, index) => ({
    start: index * 10 + first,
    end: index * 10 + first + 2,
  }));

/** The units, counting how often one of them is read. */
function counted(units: Units) {
  const reads = { count: 0 };
  const counting = new Proxy(units, {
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
