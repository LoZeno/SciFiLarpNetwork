import { error, log } from 'node:console';
import { readFile, writeFile } from 'node:fs/promises';
import { dirname, join } from 'node:path';
import process from 'node:process';
import { fileURLToPath } from 'node:url';
import { build } from 'esbuild';

const libraryDirectory = dirname(dirname(fileURLToPath(import.meta.url)));
const bundlePath = join(libraryDirectory, 'bundle', 'markdown-actions.js');
const banner =
  '// Built from MarkdownActions/src by `npm run bundle`; do not edit. It defines the global `MarkdownActions`.';
const packageDirectory = /^node_modules\/((?:@[^/]+\/)?[^/]+)\//;

async function bundle() {
  const result = await build({
    absWorkingDir: libraryDirectory,
    entryPoints: ['src/index.ts'],
    bundle: true,
    format: 'iife',
    globalName: 'MarkdownActions',
    platform: 'neutral',
    target: 'es2022',
    charset: 'utf8',
    legalComments: 'inline',
    banner: { js: banner },
    metafile: true,
    write: false,
  });
  return result.outputFiles[0].text + (await licences(result.metafile));
}

/** The licence of every package the bundle includes, which their terms ask to ship with it. */
async function licences(metafile) {
  const packages = [
    ...new Set(
      Object.keys(metafile.inputs).flatMap((input) => packageDirectory.exec(input)?.[1] ?? []),
    ),
  ].sort((one, another) => one.localeCompare(another, 'en'));
  const notices = await Promise.all(
    packages.map(async (name) => {
      const text = await readFile(join(libraryDirectory, 'node_modules', name, 'LICENSE'), 'utf8');
      return `${name}\n\n${text.trim()}`;
    }),
  );
  return notices.length === 0
    ? ''
    : `/*\nThird-party licences\n\n${notices.join('\n\n---\n\n').replaceAll('*/', '* /')}\n*/\n`;
}

const built = await bundle();
if (process.argv.includes('--check')) {
  const committed = await readFile(bundlePath, 'utf8').catch(() => '');
  if (committed !== built) {
    error('bundle/markdown-actions.js does not match src. Run `npm run bundle` and commit it.');
    process.exit(1);
  }
  log('bundle/markdown-actions.js matches src.');
} else {
  await writeFile(bundlePath, built);
  log(`Wrote ${bundlePath}`);
}
