const localOnly = Symbol('localOnlyFetch');
const localHostNames = new Set(['localhost', '127.0.0.1', '[::1]']);

function targetOf(input: Parameters<typeof fetch>[0]): URL {
  return new URL(input instanceof Request ? input.url : String(input));
}

/**
 * Wraps `fetch` so it refuses every address outside this machine. Storybook's server fetches its "What's New"
 * post from storybook.js.org whenever `storybook dev` starts, and no setting turns that off; Storybook logs the
 * refusal and carries on, so it stays offline like the application (SPEC-21).
 */
export function localOnlyFetch(next: typeof fetch): typeof fetch {
  const guarded: typeof fetch = (input, init) => {
    const target = targetOf(input);
    return localHostNames.has(target.hostname)
      ? next(input, init)
      : Promise.reject(new Error(`Storybook runs offline; it did not contact ${target.origin}.`));
  };
  return Object.assign(guarded, { [localOnly]: true });
}

/** Guards this process's `fetch` once, however often Storybook loads its main configuration. */
export function keepFetchLocal(): void {
  if (!(localOnly in globalThis.fetch)) {
    globalThis.fetch = localOnlyFetch(globalThis.fetch.bind(globalThis));
  }
}
