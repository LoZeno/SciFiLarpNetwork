import { afterEach, describe, expect, it, vi } from 'vitest';
import { ApiError } from '../../src/api/client';
import { ClientRequests, newRequestId, type RecordCommand } from '../../src/api/clientRequests';
import type { SirenEntity } from '../../src/api/siren';

const saved: SirenEntity = { class: ['saved'] };
const lost = new TypeError('Failed to fetch');

const save: RecordCommand = {
  kind: 'edit',
  subject: 'contact-1',
  action: { name: 'edit', title: 'Edit', href: '/1', method: 'PUT', type: 'application/json' },
  values: { version: 1, name: 'Vex' },
};
const changedSave: RecordCommand = { ...save, values: { version: 1, name: 'Vexis' } };

function setUp() {
  const submit = vi.fn(async (_action: unknown, _values: Readonly<Record<string, unknown>>) => {
    return saved as SirenEntity | null;
  });
  const close = vi.fn(async (_kind: string, _requestId: string) => null as SirenEntity | null);
  return { submit, close, requests: new ClientRequests(submit, close) };
}

/** Sends `save`, whose request fails with `error`. */
async function failed(error: unknown) {
  const fakes = setUp();
  fakes.submit.mockRejectedValueOnce(error);
  await fakes.requests.send(save).catch(() => undefined);
  return fakes;
}

function sentIds(submit: ReturnType<typeof setUp>['submit']): unknown[] {
  return submit.mock.calls.map(([, values]) => values.requestId);
}

describe('ClientRequests', () => {
  it('sends the values with a request id', async () => {
    const { submit, requests } = setUp();
    await requests.send(save);

    expect(submit).toHaveBeenCalledWith(save.action, {
      ...save.values,
      requestId: expect.any(String),
    });
  });

  it('gives every answered command a new id', async () => {
    const { submit, requests } = setUp();
    await requests.send(save);
    await requests.send(save);

    expect(new Set(sentIds(submit)).size).toBe(2);
  });

  it('never sends a lost command again by itself', async () => {
    const { submit } = await failed(lost);

    expect(submit).toHaveBeenCalledTimes(1);
  });

  it.each([
    ['the answer is lost', lost],
    ['the server fails', new ApiError(500, 'errors.unexpected')],
    ['the answer cannot be read', new ApiError(200, 'errors.requestFailed')],
  ])('sends the same command with the same id after %s', async (_case, error) => {
    const { submit, requests } = await failed(error);
    await requests.settle(save);
    await requests.send(save);

    expect(new Set(sentIds(submit)).size).toBe(1);
  });

  it('sends a refused command with a new id', async () => {
    const { submit, requests } = await failed(new ApiError(409, 'errors.requestIdInUse'));
    await requests.settle(save);
    await requests.send(save);

    expect(new Set(sentIds(submit)).size).toBe(2);
  });

  it('closes nothing before the same command', async () => {
    const { close, requests } = await failed(lost);
    await requests.settle(save);

    expect(close).not.toHaveBeenCalled();
  });

  it.each([
    ['changed values', changedSave],
    ['another action', { ...save, kind: 'remove' }],
    ['another record', { ...save, subject: 'contact-2' }],
  ])('closes the lost command before %s', async (_case, next) => {
    const { submit, close, requests } = await failed(lost);
    await requests.settle(next);

    expect(close).toHaveBeenCalledWith('edit', sentIds(submit)[0]);
  });

  it('tells what the closed command had done', async () => {
    const { close, requests } = await failed(lost);
    close.mockResolvedValueOnce(saved);

    expect(await requests.settle(changedSave)).toEqual({ command: save, result: saved });
  });

  it('says nothing about a closed command that had done nothing', async () => {
    const { requests } = await failed(lost);

    expect(await requests.settle(changedSave)).toBeNull();
  });

  it('closes a lost command only once', async () => {
    const { close, requests } = await failed(lost);
    await requests.settle(changedSave);
    await requests.settle(changedSave);

    expect(close).toHaveBeenCalledTimes(1);
  });

  it('tries to close it again when closing failed', async () => {
    const { close, requests } = await failed(lost);
    close.mockRejectedValueOnce(lost);
    await requests.settle(changedSave).catch(() => undefined);
    await requests.settle(changedSave);

    expect(close).toHaveBeenCalledTimes(2);
  });

  it('keeps the id when the server answers without a result', async () => {
    const { submit, requests } = setUp();
    submit.mockResolvedValueOnce(null);
    await requests.send(save).catch(() => undefined);
    await requests.send(save);

    expect(new Set(sentIds(submit)).size).toBe(1);
  });
});

describe('newRequestId', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('makes a random UUID without randomUUID, which plain HTTP pages do not have', () => {
    vi.stubGlobal('crypto', { getRandomValues: (bytes: Uint8Array) => bytes.fill(0xff) });

    expect(newRequestId()).toBe('ffffffff-ffff-4fff-bfff-ffffffffffff');
  });
});
