/**
 * Checks the locale resources against the shared conventions and throws on the first problem.
 * @param resources Locale resources keyed by file name, such as `en.json`.
 * @returns The number of English keys.
 */
export function validateLocaleResources(resources: Map<string, unknown>): number;
