import assert from 'node:assert/strict';
import { test } from 'node:test';

import { findPartProblems, readPart, slowestClasses, summaryMarkdown } from './parts-rules.mjs';

const listed = (className, method) => ({ Class: className, Method: method });
const ran = (className, method, milliseconds = 1000) => ({ className, method, milliseconds });
const part = (name, ...tests) => ({ name, milliseconds: 60_000, tests, notRun: [] });

test('reads the tests and the time of a part from its report', () => {
  const report = {
    results: {
      summary: { duration: 2500 },
      tests: [{ name: 'Items.Saves(x: 1)', status: 'passed', duration: 400, extra: { type: 'Items', method: 'Saves' } }],
    },
  };

  assert.deepEqual(readPart('part-1', report), {
    name: 'part-1',
    milliseconds: 2500,
    tests: [{ className: 'Items', method: 'Saves', milliseconds: 400 }],
    notRun: [],
  });
});

test('keeps a skipped test apart, because it did not run', () => {
  const entry = (status, method) => ({ status, duration: 400, extra: { type: 'Items', method } });
  const report = {
    results: {
      summary: { duration: 2500 },
      tests: [entry('passed', 'Saves'), entry('failed', 'Loads'), entry('skipped', 'Prints')],
    },
  };

  const { tests, notRun } = readPart('part-1', report);

  assert.deepEqual(
    { ran: tests.map(({ method }) => method), notRun: notRun.map(({ method }) => method) },
    { ran: ['Saves', 'Loads'], notRun: ['Prints'] },
  );
});

test('reports a skipped case of a theory whose other cases reach the listed count', () => {
  const problems = findPartProblems(
    [listed('Items', 'Saves')],
    [{ ...part('part-1', ran('Items', 'Saves')), notRun: [ran('Items', 'Saves')] }],
  );

  assert.deepEqual(problems, ['Skipped: Items.Saves']);
});

test('accepts parts that together run every test once', () => {
  const problems = findPartProblems(
    [listed('Items', 'Saves'), listed('News', 'Shows')],
    [part('part-1', ran('Items', 'Saves')), part('part-2', ran('News', 'Shows'))],
  );

  assert.deepEqual(problems, []);
});

test('reports a test that ran in no part', () => {
  const problems = findPartProblems(
    [listed('Items', 'Saves'), listed('News', 'Shows')],
    [part('part-1', ran('Items', 'Saves'))],
  );

  assert.deepEqual(problems, ['Ran 0 of 1 tests: News.Shows']);
});

test('reports a theory with a case that did not run', () => {
  const problems = findPartProblems(
    [listed('Items', 'Saves'), listed('Items', 'Saves')],
    [part('part-1', ran('Items', 'Saves'))],
  );

  assert.deepEqual(problems, ['Ran 1 of 2 tests: Items.Saves']);
});

test('reports a test that ran in two parts', () => {
  const problems = findPartProblems(
    [listed('Items', 'Saves')],
    [part('part-1', ran('Items', 'Saves')), part('part-2', ran('Items', 'Saves'))],
  );

  assert.deepEqual(problems, ['Ran in more than one part (part-1, part-2): Items.Saves']);
});

test('accepts a theory whose cases are only known at run time', () => {
  const problems = findPartProblems(
    [listed('Items', 'Saves')],
    [part('part-1', ran('Items', 'Saves'), ran('Items', 'Saves'))],
  );

  assert.deepEqual(problems, []);
});

test('puts the class with the longest total time first', () => {
  const classes = slowestClasses(
    [part('part-1', ran('Items', 'Saves', 300), ran('News', 'Shows', 200), ran('News', 'Hides', 200))],
    1,
  );

  assert.deepEqual(classes, [{ className: 'News', tests: 2, milliseconds: 400 }]);
});

test('shows the number of tests, the time of each part and the slowest classes', () => {
  const markdown = summaryMarkdown([
    part('part-1', ran('SciFiLarpNetwork.Backend.Tests.Integration.Items.ItemTests', 'Saves', 3000)),
  ]);

  assert.equal(
    markdown,
    [
      '## .NET integration tests',
      '',
      '1 integration tests ran.',
      '',
      '| Part | Tests | Time |',
      '| --- | --: | --: |',
      '| part-1 | 1 | 60 s |',
      '',
      '| Ten slowest test classes | Tests | Time |',
      '| --- | --: | --: |',
      '| Items.ItemTests | 1 | 3 s |',
      '',
    ].join('\n'),
  );
});
