import { readFileSync, statSync } from 'node:fs';
import { join, resolve } from 'node:path';
import process from 'node:process';
import { fileURLToPath, URL } from 'node:url';

const shortCommitLength = 7;

function repositoryRoot() {
  return fileURLToPath(new URL('../../', import.meta.url));
}

/**
 * The version the About page shows for the web client (WEBFORM-37), in the form the server reports for itself: the
 * `<Version>` of `Directory.Build.props`, then `+` and the commit's first 7 characters when the commit is known.
 */
export function versionFrom(buildProps, commit) {
  const version = /<Version>\s*([^<\s]+)\s*<\/Version>/.exec(buildProps)?.[1];
  if (version === undefined) {
    throw new Error('Directory.Build.props has no <Version>.');
  }

  const shortCommit = commit?.trim().slice(0, shortCommitLength) ?? '';
  return shortCommit === '' ? version : `${version}+${shortCommit}`;
}

/**
 * The commit `HEAD` names, read from Git's own files rather than by running `git`, which would be looked up on
 * `PATH`. `read` returns a file inside the Git directory by its relative path, or `null` when it is missing.
 */
export function commitFrom(read) {
  const head = read('HEAD')?.trim();
  if (!head) {
    return null;
  }

  const ref = /^ref:\s*(\S+)$/.exec(head)?.[1];
  if (ref === undefined) {
    return head;
  }

  const loose = read(ref)?.trim();
  if (loose) {
    return loose;
  }

  const packed = read('packed-refs')
    ?.split('\n')
    .map((line) => line.trim().split(' '))
    .find(([, name]) => name === ref);
  return packed?.[0] ?? null;
}

/** The Git directory a worktree's `.git` file names on its `gitdir:` line, or `null` when it names none. */
export function gitDirectoryPointer(text) {
  const prefix = 'gitdir:';
  const line = text.split('\n').find((candidate) => candidate.startsWith(prefix));
  const directory = line?.slice(prefix.length).trim();
  return directory ? directory : null;
}

function readText(path) {
  try {
    return readFileSync(path, 'utf8');
  } catch {
    return null;
  }
}

/**
 * The commit the build bakes in: `sourceCommit` when it is set, otherwise the checkout's, and `null` when there is
 * no Git checkout (`read` is `null`). A checkout whose commit this script cannot read, such as reftable ref storage,
 * stops a production build (`requireCommit`): a bare version would make the About page warn about different releases
 * although the server was built from the same commit. Tests and the development server go on with the bare version.
 */
export function buildCommit(read, { requireCommit, sourceCommit }) {
  const givenCommit = sourceCommit?.trim();
  if (givenCommit) {
    return givenCommit;
  }

  if (read === null) {
    return null;
  }

  const commit = commitFrom(read);
  if (commit === null && requireCommit) {
    throw new Error(
      'The web client cannot read the commit of this Git checkout from HEAD, the branch file or packed-refs. Set SOURCE_COMMIT to the commit the server was built from.',
    );
  }
  return commit;
}

/**
 * Reads Git's files from the repository's Git directory, or is `null` without one. In a worktree `.git` is a file
 * naming that directory, whose `commondir` holds the branches it shares with the main checkout.
 */
function gitFileReader(root) {
  const dotGit = join(root, '.git');
  let gitDirectory = dotGit;
  try {
    if (statSync(dotGit).isFile()) {
      const pointer = gitDirectoryPointer(readText(dotGit) ?? '');
      gitDirectory = pointer === null ? dotGit : resolve(root, pointer);
    }
  } catch {
    return null;
  }

  const common = readText(join(gitDirectory, 'commondir'))?.trim();
  const commonDirectory = common ? resolve(gitDirectory, common) : gitDirectory;
  return (path) => readText(join(gitDirectory, path)) ?? readText(join(commonDirectory, path));
}

/**
 * Vite's `define` entry that bakes the web client's version into the build as `__APP_VERSION__`. `requireCommit`
 * makes a Git checkout whose commit cannot be read stop the build; the `SOURCE_COMMIT` environment variable names
 * the commit instead of the checkout.
 */
export function appVersionDefine({ requireCommit }) {
  const root = repositoryRoot();
  const buildProps = readFileSync(join(root, 'Directory.Build.props'), 'utf8');
  const commit = buildCommit(gitFileReader(root), {
    requireCommit,
    sourceCommit: process.env.SOURCE_COMMIT,
  });
  return { __APP_VERSION__: JSON.stringify(versionFrom(buildProps, commit)) };
}
