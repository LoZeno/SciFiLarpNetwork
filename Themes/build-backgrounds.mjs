import { mkdir, readFile, writeFile } from "node:fs/promises";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { renderBackground } from "./background-art.mjs";

const directory = dirname(fileURLToPath(import.meta.url));
const outputDirectory = join(directory, "backgrounds");
const checkOnly = process.argv.includes("--check");

const { themes } = JSON.parse(await readFile(join(directory, "themes.json"), "utf8"));
await mkdir(outputDirectory, { recursive: true });

const stale = [];
for (const theme of themes) {
  const file = join(outputDirectory, `${theme.name}.svg`);
  const expected = renderBackground(theme);
  if (checkOnly) {
    const actual = await readFile(file, "utf8").catch(() => "");
    if (actual.replace(/\r\n/g, "\n") !== expected) stale.push(`${theme.name}.svg`);
  } else {
    await writeFile(file, expected, "utf8");
  }
}

if (stale.length > 0) {
  console.error(
    `Theme backgrounds are out of date: ${stale.join(", ")}. Run "node Themes/build-backgrounds.mjs".`,
  );
  process.exit(1);
}
console.log(`${checkOnly ? "Checked" : "Wrote"} ${themes.length} theme backgrounds.`);
