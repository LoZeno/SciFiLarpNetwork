import { describe, expect, it } from 'vitest';
import { versionFrom } from '../scripts/app-version.mjs';

const buildProps = '<Project><PropertyGroup><Version>0.1.0</Version></PropertyGroup></Project>';

describe('versionFrom', () => {
  it('adds the first 7 characters of the commit, as the server does', () => {
    expect(versionFrom(buildProps, 'cb688009e2446120308cf0724be1e242ea9531db\n')).toBe(
      '0.1.0+cb68800',
    );
  });

  it('is the bare version when the commit is unknown', () => {
    expect(versionFrom(buildProps, null)).toBe('0.1.0');
  });

  it('refuses build properties without a version', () => {
    expect(() => versionFrom('<Project />', null)).toThrow(
      'Directory.Build.props has no <Version>.',
    );
  });
});
