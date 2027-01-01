const commonNamespace = 'SciFiLarpNetwork.Backend.Tests.Integration.';

/** Reads the CTRF report xUnit writes for one part. A skipped test checks nothing, so it is kept apart from those that ran. */
export function readPart(name, report) {
  const { summary, tests } = report.results;
  return {
    name,
    milliseconds: summary.duration,
    tests: tests.filter(hasRun).map(readTest),
    notRun: tests.filter((test) => !hasRun(test)).map(readTest),
  };
}

function hasRun({ status }) {
  return status === 'passed' || status === 'failed';
}

function readTest({ duration, extra }) {
  return { className: extra.type, method: extra.method, milliseconds: duration };
}

/**
 * Compares the tests that ran in every part with the tests in the project.
 *
 * Tests are counted per method, because xUnit shortens long arguments and two cases can then share a display name. A
 * theory whose cases are only known at run time is in the project once and runs more often, so only a lower count is a
 * problem. Its other cases would hide a skipped one, so skipped tests are reported by themselves. Whole collections go
 * to one part, so a method never belongs to two.
 *
 * @param projectTests what `-list full/json -preEnumerateTheories` lists.
 * @returns one message for each skipped test, and for each method with a missing test or with tests in more than one part.
 */
export function findPartProblems(projectTests, parts) {
  const expected = countBy(projectTests, (test) => `${test.Class}.${test.Method}`);
  const ranInParts = parts.map((part) => ({
    name: part.name,
    counts: countBy(part.tests, (test) => `${test.className}.${test.method}`),
  }));

  return [
    ...parts.flatMap((part) => part.notRun).map((test) => `Skipped: ${test.className}.${test.method}`),
    ...[...expected].flatMap(([method, count]) => methodProblems(method, count, ranInParts)),
  ];
}

function methodProblems(method, expectedCount, ranInParts) {
  const ran = ranInParts.filter(({ counts }) => counts.has(method));
  if (ran.length > 1) {
    return [`Ran in more than one part (${ran.map(({ name }) => name).join(', ')}): ${method}`];
  }

  const ranCount = ran[0]?.counts.get(method) ?? 0;
  return ranCount < expectedCount ? [`Ran ${ranCount} of ${expectedCount} tests: ${method}`] : [];
}

function countBy(items, keyOf) {
  const counts = new Map();
  for (const item of items) {
    const key = keyOf(item);
    counts.set(key, (counts.get(key) ?? 0) + 1);
  }

  return counts;
}

export function slowestClasses(parts, count) {
  const classes = new Map();
  for (const { className, milliseconds } of parts.flatMap((part) => part.tests)) {
    const total = classes.get(className) ?? { className, tests: 0, milliseconds: 0 };
    total.tests += 1;
    total.milliseconds += milliseconds;
    classes.set(className, total);
  }

  return [...classes.values()]
    .sort((first, second) => second.milliseconds - first.milliseconds)
    .slice(0, count);
}

export function summaryMarkdown(parts) {
  const testCount = parts.reduce((sum, part) => sum + part.tests.length, 0);
  return [
    '## .NET integration tests',
    '',
    `${testCount} integration tests ran.`,
    '',
    '| Part | Tests | Time |',
    '| --- | --: | --: |',
    ...parts.map((part) => `| ${part.name} | ${part.tests.length} | ${seconds(part.milliseconds)} |`),
    '',
    '| Ten slowest test classes | Tests | Time |',
    '| --- | --: | --: |',
    ...slowestClasses(parts, 10).map(
      ({ className, tests, milliseconds }) =>
        `| ${className.replace(commonNamespace, '')} | ${tests} | ${seconds(milliseconds)} |`,
    ),
    '',
  ].join('\n');
}

function seconds(milliseconds) {
  return `${Math.round(milliseconds / 1000)} s`;
}
