import { error, log } from 'node:console';
import { mkdir, readFile, writeFile } from 'node:fs/promises';
import { dirname, join } from 'node:path';
import process from 'node:process';
import { fileURLToPath } from 'node:url';

// The Management application embeds the toolbar library's bundled file and runs its shared cases, so the .NET build
// needs no Node (SPEC-60). Those files are copied from the version the web client installs, and CI fails when they differ.
const frontendDirectory = dirname(dirname(fileURLToPath(import.meta.url)));
const packageDirectory = join(frontendDirectory, 'node_modules', 'markdown-toolbar-actions');
const copyDirectory = join(frontendDirectory, '..', 'Management', 'markdown-toolbar-actions');
const files = ['bundle/markdown-actions.js', 'tests/cases.json', 'LICENSE', 'package.json'];

function copyName(file) {
  return file.split('/').at(-1);
}

async function differences() {
  const results = await Promise.all(
    files.map(async (file) => {
      const installed = await readFile(join(packageDirectory, file), 'utf8');
      const committed = await readFile(join(copyDirectory, copyName(file)), 'utf8').catch(() => '');
      return installed === committed ? [] : [copyName(file)];
    }),
  );
  return results.flat();
}

async function copy() {
  await mkdir(copyDirectory, { recursive: true });
  await Promise.all(
    files.map(async (file) =>
      writeFile(join(copyDirectory, copyName(file)), await readFile(join(packageDirectory, file))),
    ),
  );
  log(`Copied markdown-toolbar-actions to ${copyDirectory}`);
}

if (process.argv.includes('--check')) {
  const changed = await differences();
  if (changed.length > 0) {
    error(
      `Management/markdown-toolbar-actions differs from the installed package: ${changed.join(', ')}. ` +
        'Run `npm run markdown-toolbar:copy` in Frontend and commit the files.',
    );
    process.exit(1);
  }
  log('Management/markdown-toolbar-actions matches the installed package.');
} else {
  await copy();
}
