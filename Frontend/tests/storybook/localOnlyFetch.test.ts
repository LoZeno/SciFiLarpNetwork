import { afterEach, describe, expect, it, vi } from 'vitest';
import { keepFetchLocal, localOnlyFetch } from '../../.storybook/localOnlyFetch';

function guardedFetch() {
  const next = vi.fn<typeof fetch>(async () => new Response('ok'));
  return { next, guarded: localOnlyFetch(next) };
}

describe('localOnlyFetch', () => {
  it('refuses an address outside this machine', async () => {
    const { guarded } = guardedFetch();

    await expect(guarded('https://storybook.js.org/whats-new/v1')).rejects.toThrow(
      'https://storybook.js.org',
    );
  });

  it('does not send a request to an address outside this machine', async () => {
    const { next, guarded } = guardedFetch();

    await guarded(new Request('https://storybook.js.org/versions.json')).catch(() => undefined);

    expect(next).not.toHaveBeenCalled();
  });

  it.each(['http://localhost:6006/index.json', 'http://127.0.0.1:6006/', 'http://[::1]:6006/'])(
    'passes %s on',
    async (address) => {
      const { next, guarded } = guardedFetch();

      await guarded(address);

      expect(next).toHaveBeenCalledWith(address, undefined);
    },
  );
});

describe('keepFetchLocal', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('makes the global fetch refuse addresses outside this machine', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn<typeof fetch>(async () => new Response('ok')),
    );

    keepFetchLocal();

    await expect(fetch('https://storybook.js.org/whats-new/v1')).rejects.toThrow();
  });

  it('guards the global fetch only once when called again', () => {
    vi.stubGlobal(
      'fetch',
      vi.fn<typeof fetch>(async () => new Response('ok')),
    );
    keepFetchLocal();
    const guarded = globalThis.fetch;

    keepFetchLocal();

    expect(globalThis.fetch).toBe(guarded);
  });
});
