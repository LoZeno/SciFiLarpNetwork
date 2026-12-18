import { describe, expect, it } from 'vitest';
import {
  buildCommit,
  commitFrom,
  gitDirectoryPointer,
  versionFrom,
} from '../scripts/app-version.mjs';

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

const commit = 'cb688009e2446120308cf0724be1e242ea9531db';

/** Reads Git's files from a map of their paths inside the Git directory, as `commitFrom` asks for them. */
function gitFiles(files: Readonly<Record<string, string>>) {
  return (path: string) => files[path] ?? null;
}

describe('commitFrom', () => {
  it('reads a detached HEAD, as CI checks out a commit', () => {
    expect(commitFrom(gitFiles({ HEAD: `${commit}\n` }))).toBe(commit);
  });

  it("reads the branch's own file", () => {
    expect(
      commitFrom(gitFiles({ HEAD: 'ref: refs/heads/main\n', 'refs/heads/main': `${commit}\n` })),
    ).toBe(commit);
  });

  it('reads a branch Git packed into packed-refs', () => {
    expect(
      commitFrom(
        gitFiles({
          HEAD: 'ref: refs/heads/main\n',
          'packed-refs': `# pack-refs with: peeled fully-peeled sorted\n0000000000000000000000000000000000000000 refs/heads/other\n${commit} refs/heads/main\n`,
        }),
      ),
    ).toBe(commit);
  });

  it('is unknown without Git', () => {
    expect(commitFrom(gitFiles({}))).toBeNull();
  });

  it.each([
    ['gitdir: ../.git/worktrees/one\n', '../.git/worktrees/one'],
    ['gitdir:C:/repo/.git/worktrees/one', 'C:/repo/.git/worktrees/one'],
    ['gitdir:   /repo/.git/worktrees/a b  \r\n', '/repo/.git/worktrees/a b'],
    ['not a pointer', null],
    ['gitdir:   \n', null],
  ])("reads the Git directory a worktree's .git file %j names", (text, directory) => {
    expect(gitDirectoryPointer(text)).toBe(directory);
  });

  it('is unknown for a branch with no commit yet', () => {
    expect(commitFrom(gitFiles({ HEAD: 'ref: refs/heads/main\n' }))).toBeNull();
  });
});

describe('buildCommit', () => {
  const productionBuild = { requireCommit: true };
  const reftableCheckout = gitFiles({ HEAD: 'ref: refs/heads/.invalid\n' });
  const sourceCommit = '0123456789abcdef0123456789abcdef01234567';

  it('is unknown when the build has no Git checkout', () => {
    expect(buildCommit(null, productionBuild)).toBeNull();
  });

  it("is the checkout's commit", () => {
    expect(buildCommit(gitFiles({ HEAD: `${commit}\n` }), productionBuild)).toBe(commit);
  });

  it('stops a production build when a Git checkout names no commit it can read', () => {
    expect(() => buildCommit(reftableCheckout, productionBuild)).toThrow(
      'The web client cannot read the commit of this Git checkout',
    );
  });

  it('names SOURCE_COMMIT as the way through when it stops a production build', () => {
    expect(() => buildCommit(reftableCheckout, productionBuild)).toThrow('SOURCE_COMMIT');
  });

  it('lets tests, Storybook and the development server run on a checkout it cannot read', () => {
    expect(buildCommit(reftableCheckout, { requireCommit: false })).toBeNull();
  });

  it('takes SOURCE_COMMIT before the checkout', () => {
    expect(
      buildCommit(gitFiles({ HEAD: `${commit}\n` }), { ...productionBuild, sourceCommit }),
    ).toBe(sourceCommit);
  });

  it('takes SOURCE_COMMIT when the checkout cannot be read', () => {
    expect(buildCommit(reftableCheckout, { ...productionBuild, sourceCommit })).toBe(sourceCommit);
  });

  it('takes SOURCE_COMMIT without a Git checkout', () => {
    expect(buildCommit(null, { ...productionBuild, sourceCommit })).toBe(sourceCommit);
  });

  it('ignores a blank SOURCE_COMMIT', () => {
    expect(
      buildCommit(gitFiles({ HEAD: `${commit}\n` }), { ...productionBuild, sourceCommit: ' ' }),
    ).toBe(commit);
  });
});
