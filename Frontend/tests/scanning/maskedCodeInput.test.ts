import { afterEach, describe, expect, it, vi } from 'vitest';
import { maskedCodeInputProps } from '../../src/scanning/maskedCodeInput';

describe('masked code input', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('is a text field drawn as dots where the browser can draw it so', () => {
    vi.stubGlobal('CSS', { supports: () => true });

    expect(maskedCodeInputProps()).toEqual({ type: 'text', className: 'masked-code' });
  });

  it('falls back to a password field where the browser cannot draw a text field as dots', () => {
    vi.stubGlobal('CSS', { supports: () => false });

    expect(maskedCodeInputProps()).toEqual({ type: 'password' });
  });

  it('falls back to a password field where the browser has no CSS feature check', () => {
    vi.stubGlobal('CSS', undefined);

    expect(maskedCodeInputProps()).toEqual({ type: 'password' });
  });

  it('asks the browser about the exact masking property it relies on', () => {
    const supports = vi.fn(() => true);
    vi.stubGlobal('CSS', { supports });

    maskedCodeInputProps();

    expect(supports.mock.calls).toEqual([['-webkit-text-security', 'disc']]);
  });
});
