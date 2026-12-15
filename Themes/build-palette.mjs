import { readFile, writeFile } from "node:fs/promises";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { checkPalettes, derivePalettes, readThemesFile, renderPaletteCss } from "./palette.mjs";

const directory = dirname(fileURLToPath(import.meta.url));
const outputFile = join(directory, "palette.css");
const checkOnly = process.argv.includes("--check");
const listAll = process.argv.includes("--list");

const themesFile = readThemesFile(await readFile(join(directory, "themes.json"), "utf8"));
const checks = checkPalettes(derivePalettes(themesFile.themes), themesFile.status);

const describe = (check) =>
  `${check.passed ? "ok  " : "FAIL"} ${check.kind}: ${check.subject} = ${check.value.toFixed(3)} (at least ${check.minimum})`;

function lowestOfEachKind() {
  const lowest = new Map();
  for (const check of checks) {
    if ((lowest.get(check.kind)?.value ?? Infinity) > check.value) lowest.set(check.kind, check);
  }
  return [...lowest.values()];
}

const failures = checks.filter((check) => !check.passed);
console.log(
  `${listAll ? "Every pair checked" : "Lowest pair of each kind"} (${checks.length} checks; --list shows all):`,
);
for (const check of listAll ? checks : [...lowestOfEachKind(), ...failures]) {
  console.log(`  ${describe(check)}`);
}

if (failures.length > 0) {
  console.error(`The theme palette breaks ${failures.length} SPEC-53 rule(s); nothing was written.`);
  process.exit(1);
}

const expected = renderPaletteCss(themesFile);
if (checkOnly) {
  const actual = await readFile(outputFile, "utf8").catch(() => "");
  if (actual.replace(/\r\n/g, "\n") !== expected) {
    console.error('Themes/palette.css is out of date. Run "node Themes/build-palette.mjs".');
    process.exit(1);
  }
} else {
  await writeFile(outputFile, expected, "utf8");
}
console.log(`${checkOnly ? "Checked" : "Wrote"} the palette of ${themesFile.themes.length} themes.`);
