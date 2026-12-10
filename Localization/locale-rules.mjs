const keyPattern = /^[a-z][a-zA-Z0-9]*(?:\.[a-z][a-zA-Z0-9]*)+$/;
const pluralForms = new Set(["zero", "one", "two", "few", "many", "other"]);
const highestCountedWholeNumber = 200;

/**
 * Checks the locale resources against the shared conventions and throws on the first problem.
 * @param {Map<string, unknown>} resources Locale resources keyed by file name, such as `en.json`.
 * @returns {number} The number of English keys.
 */
export function validateLocaleResources(resources) {
  for (const file of ["en.json", "it.json"]) {
    if (!resources.has(file)) {
      throw new Error(`Required locale resource is missing: ${file}`);
    }
  }

  const english = resources.get("en.json");
  if (!isStringMap(english)) {
    throw new Error("The English locale resource must be a JSON object.");
  }

  const englishKeys = Object.keys(english).sort(byKey);
  if (englishKeys.length === 0) {
    throw new Error("The English locale resource must contain translation keys.");
  }

  for (const key of englishKeys) {
    if (!keyPattern.test(key)) {
      throw new Error(`English locale contains a non-namespaced translation key: "${key}".`);
    }
  }

  const pluralBases = englishPluralBases(englishKeys);
  const plainKeys = englishKeys.filter((key) => pluralBaseOf(key, pluralBases) === undefined);

  for (const [file, resource] of resources) {
    validateLocale(file, resource, plainKeys, pluralBases);
  }

  return englishKeys.length;
}

function validateLocale(file, resource, plainKeys, pluralBases) {
  if (!isStringMap(resource)) {
    throw new Error(`${file} must contain a JSON object.`);
  }

  for (const [key, value] of Object.entries(resource)) {
    if (typeof value !== "string" || value.trim().length === 0) {
      throw new Error(`${file} contains a missing or empty translation for "${key}".`);
    }
  }

  const keys = Object.keys(resource).sort(byKey);
  const localePlainKeys = keys.filter((key) => pluralBaseOf(key, pluralBases) === undefined);
  const missing = plainKeys.filter((key) => !Object.hasOwn(resource, key));
  const extra = localePlainKeys.filter((key) => !plainKeys.includes(key));

  if (missing.length > 0 || extra.length > 0) {
    throw new Error(
      `${file} keys differ from en.json. Missing: ${missing.join(", ") || "none"}; extra: ${extra.join(", ") || "none"}.`,
    );
  }

  validatePluralForms(file, keys, pluralBases);
}

function validatePluralForms(file, keys, pluralBases) {
  const rules = new Intl.PluralRules(languageOf(file));
  const usedForms = new Set(rules.resolvedOptions().pluralCategories);
  const requiredForms = new Set(["other"]);
  for (let count = 0; count <= highestCountedWholeNumber; count++) {
    requiredForms.add(rules.select(count));
  }

  for (const base of pluralBases) {
    const forms = keys.filter((key) => pluralBaseOf(key, pluralBases) === base).map(formOf);
    const unused = forms.filter((form) => !usedForms.has(form));
    if (unused.length > 0) {
      throw new Error(`${file} has plural forms its language does not use for "${base}": ${unused.join(", ")}.`);
    }

    const missing = [...requiredForms].filter((form) => !forms.includes(form));
    if (missing.length > 0) {
      throw new Error(`${file} is missing plural forms for "${base}": ${missing.join(", ")}.`);
    }
  }
}

function englishPluralBases(englishKeys) {
  const bases = new Set(englishKeys.filter((key) => formOf(key) === "other").map(baseOf));

  for (const key of englishKeys) {
    if (bases.has(key)) {
      throw new Error(`English locale has "${key}" both as a plain key and as a plural group.`);
    }

    if (pluralForms.has(formOf(key)) && !bases.has(baseOf(key))) {
      throw new Error(`English locale has the plural form "${key}" without "${baseOf(key)}.other".`);
    }
  }

  return bases;
}

function pluralBaseOf(key, pluralBases) {
  return pluralForms.has(formOf(key)) && pluralBases.has(baseOf(key)) ? baseOf(key) : undefined;
}

function formOf(key) {
  return key.slice(key.lastIndexOf(".") + 1);
}

function baseOf(key) {
  return key.slice(0, key.lastIndexOf("."));
}

function languageOf(file) {
  return file.replace(/\.json$/, "");
}

function byKey(left, right) {
  return left.localeCompare(right, "en");
}

function isStringMap(value) {
  return value !== null && typeof value === "object" && !Array.isArray(value);
}
