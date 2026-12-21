# Localization conventions

English (`en`) is the source and fallback language. Italian (`it`) is the initial additional supported language. Locale resource files are UTF-8 JSON string maps in the repository-level `Localization/` directory, with stable, namespaced keys and matching key sets in every locale. Add a language by adding its locale JSON file and translating every existing key; do not change application or domain logic to add a locale.

Run the locale completeness check from the repository root:

```powershell
node Localization/validate.mjs
```

From `Frontend/`, run `npm run locales:check` or `node ../Localization/validate.mjs`. The frontend's `npm run check` also runs this validator. It verifies that English and Italian are present, JSON resources parse, every locale has exactly the English key set apart from the forms of plural groups (see below), and no translation value is empty. The rules live in `Localization/locale-rules.mjs`, tested by the frontend suite. Add framework-specific missing-key/runtime fallback checks with the corresponding application integration.

Use namespaced keys such as `common.save`, `validation.required`, and `errors.unauthorized`. Backend error codes are stable machine-readable identifiers and map to localized resource keys; clients must not infer behavior by parsing English error prose. Keep locale selection separate from formatting and storage: use locale-aware formatters for dates, times, and numbers, while persisting culture-independent values.

English is the default when no valid user preference or deployment default is configured. Resolve deployment defaults and persisted user preferences at the application boundary; anonymous preference persistence is client-local. Applying a changed locale must not discard unsaved user work. The web client's player screens show the language selector only before sign-in: device registration, network selection, and sign-in without a known network set `offersLanguageChoice` on `PlayerShell`, and `NetworkScreen`, which only screens before sign-in use, always has it. `SignedInScreen` has none. The exact preference synchronization mechanism is established with the authenticated application workflows.

Words that agree with a noun in Italian (adjectives and participles such as "New", "Archived", "Show archived") get one key per noun in that noun's namespace, for example `players.new` ("Nuovo") and `networks.new` ("Nuova"). Never reuse another screen's key for such a word, even when the English text is the same. Verbs and other words that do not change with the noun (such as "Edit", "Archive", "Cancel") may be shared.

A text that changes with a count is a plural group: keys `<base>.<form>`, where the form is a CLDR plural category (`zero`, `one`, `two`, `few`, `many`, `other`), for example `items.confirmPrint.one` and `items.confirmPrint.other`. Write each form as a whole sentence with `{0}` for the count. Every locale has `.other` and every form its language uses for the whole numbers 0 to 200; it may add the other forms of its language, and the validator rejects forms the language never uses. English sets which groups exist; a plural base is never also a plain key. Pick the text with `translatePlural(locale, key, count)` in the React client and `LocalizationCatalog.TryGetPluralText(key, locale, count, out text)` (Management: `IManagementLocalizer.TranslatePlural`) in .NET. A missing form falls back to the locale's `.other`, then to English. The React client uses `Intl.PluralRules`; `LocalizationCatalog` holds one rule per supported language, so adding a language also adds its CLDR rule there. Never pick a form by comparing the count in feature code. See [SPEC-40](../specifications/SPEC-40-management-text-fixes.md).

Only application-owned UI, accessibility, validation, and error text belongs in translation resources. Never automatically translate user-authored Player, Character, Event, Message, News story, Personal file, Item, or other LARP content. Preserve its Unicode text as entered, including Italian diacritics.

The shared resources establish the baseline strings and key contract before feature UI exists. Each application may add its own namespaced keys to the same locale files. The React client imports these shared JSON resources, uses English for an unset/invalid preference, and sends the selected locale through `Accept-Language`; runtime assets must remain local for offline venue operation. Backend and Avalonia integration follow their corresponding roadmap tasks.
