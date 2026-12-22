import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { SirenAction } from '../../src/api/siren';
import { sirenMediaType } from '../../src/api/siren';
import { previewNotes } from '../../src/contacts/contacts';
import { createDeviceApiClient } from '../../src/device/deviceApi';
import { endCharacterSession } from '../../src/networks/characterSession';

const address = `${window.location.origin}/api/v1/thing`;
const write: SirenAction = {
  name: 'write',
  title: 'Write',
  method: 'POST',
  href: address,
  type: 'application/json',
};

/** A server whose answer starts after `delay` milliseconds, unless the request is cancelled first. */
function answerAfter(delay: number): typeof fetch {
  return (_input, init) =>
    new Promise((resolve, reject) => {
      init?.signal?.addEventListener('abort', () => reject(new Error('Aborted')));
      setTimeout(
        () => resolve(new Response('{}', { headers: { 'Content-Type': sirenMediaType } })),
        delay,
      );
    });
}

/** Where the request stands once `elapsed` milliseconds have passed. */
async function outcomeAfter(request: Promise<unknown>, elapsed: number): Promise<string> {
  const outcome = request.then(
    () => 'answered',
    () => 'given up',
  );
  await vi.advanceTimersByTimeAsync(elapsed);
  return outcome;
}

describe('Time limits of the player requests (SPEC-58)', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.stubGlobal('fetch', answerAfter(20_000));
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  const client = () => createDeviceApiClient(() => 'en');

  it('gives up on a read whose answer has not started after 15 seconds', async () => {
    expect(await outcomeAfter(client().getResource(address), 20_000)).toBe('given up');
  });

  it('gives up on a write whose caller says that it may', async () => {
    const request = client().submitAction(write, { name: 'Vex' }, { mayGiveUp: true });

    expect(await outcomeAfter(request, 20_000)).toBe('given up');
  });

  it('waits for the answer to any other write, whatever its values', async () => {
    const request = client().submitAction(write, { requestId: 'r-1', code: 'QX7' });

    expect(await outcomeAfter(request, 20_000)).toBe('answered');
  });

  it('gives up on ending the character session, which is safe to send again', async () => {
    const request = endCharacterSession(client(), write);

    expect(await outcomeAfter(request, 20_000)).toBe('given up');
  });

  it('gives up on the notes preview, which only reads', async () => {
    const request = previewNotes(client(), write, '**Owes** me');

    expect(await outcomeAfter(request, 20_000)).toBe('given up');
  });
});
