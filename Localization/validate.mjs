import { readdir, readFile } from "node:fs/promises";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { validateLocaleResources } from "./locale-rules.mjs";

const directory = dirname(fileURLToPath(import.meta.url));
const localeFiles = (await readdir(directory))
  .filter((file) => /^[a-z]{2}(?:-[A-Z]{2})?\.json$/.test(file))
  .sort();

const resources = new Map(
  await Promise.all(
    localeFiles.map(async (file) => [
      file,
      JSON.parse(await readFile(join(directory, file), "utf8")),
    ]),
  ),
);
const keyCount = validateLocaleResources(resources);

console.log(
  `Validated ${localeFiles.length} locale resources with ${keyCount} keys.`,
);
