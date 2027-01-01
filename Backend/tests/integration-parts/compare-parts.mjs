import { error, log } from 'node:console';
import { readdir, readFile } from 'node:fs/promises';
import { join } from 'node:path';
import process from 'node:process';

import { findPartProblems, readPart, summaryMarkdown } from './parts-rules.mjs';

const directory = process.argv[2];
if (directory === undefined) {
  error('Usage: node compare-parts.mjs <folder with project-tests.json and the part-*.json reports>');
  process.exit(2);
}

const readJson = async (file) => JSON.parse(await readFile(join(directory, file), 'utf8'));
const reportFiles = (await readdir(directory)).filter((file) => /^part-.+\.json$/.test(file)).sort();
const parts = await Promise.all(
  reportFiles.map(async (file) => readPart(file.replace('.json', ''), await readJson(file))),
);
log(summaryMarkdown(parts));

const problems = findPartProblems(await readJson('project-tests.json'), parts);
if (problems.length > 0) {
  error('The parts did not run every integration test exactly once:');
  problems.forEach((problem) => error(`- ${problem}`));
  process.exitCode = 1;
}
