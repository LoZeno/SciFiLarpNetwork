import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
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

function currentCommit(root) {
  try {
    return execFileSync('git', ['rev-parse', 'HEAD'], {
      cwd: root,
      encoding: 'utf8',
      stdio: ['ignore', 'pipe', 'ignore'],
    });
  } catch {
    return null;
  }
}

/** Vite's `define` entry that bakes the web client's version into the build as `__APP_VERSION__`. */
export function appVersionDefine() {
  const root = repositoryRoot();
  const buildProps = readFileSync(join(root, 'Directory.Build.props'), 'utf8');
  return { __APP_VERSION__: JSON.stringify(versionFrom(buildProps, currentCommit(root))) };
}
