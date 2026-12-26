type CollectGarbage = (options: {
  readonly type: 'major';
  readonly execution: 'async';
}) => Promise<void>;

function endsByItself({ effect }: Animation): boolean {
  return effect !== null && effect.getComputedTiming().endTime !== Infinity;
}

/**
 * Waits for the running animations and lets the browser throw away the finished ones, which it otherwise does at a
 * time of its own. That sets off the Chrome fault of SPEC-62. Only the browser test run gives a page the `gc` it
 * needs; a story opened by hand, or in jsdom, just goes on.
 */
export async function forgetFinishedAnimations(): Promise<void> {
  const { gc } = globalThis as { readonly gc?: CollectGarbage };
  if (gc === undefined) {
    return;
  }
  await Promise.allSettled(
    document
      .getAnimations()
      .filter(endsByItself)
      .map((animation) => animation.finished),
  );
  await gc({ type: 'major', execution: 'async' });
}
