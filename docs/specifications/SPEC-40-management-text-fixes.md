# SPEC-40: Management application text fixes and shared plural texts

## Purpose and scope

Fix two texts in the Management application that read wrong. Both were found while writing the user wiki on 2026-12-05.

The first fix needs a text that changes with a count. The same locale files serve the Frontend, the Backend and the Management application, and many more counted texts will follow in the Frontend. So this specification also adds one shared way to write and pick plural texts, for every application.

Requested by the user on 2026-12-05. The plural helper was added to the scope by the user on 2026-12-05. No behaviour changes apart from the texts shown.

## Dependencies

- The print confirmations of [MANAGER-06](legacy-features/manager-tabs/MANAGER-06-items-components.md), [MANAGER-07](legacy-features/manager-tabs/MANAGER-07-substances-ingredients.md) and [MANAGER-08](legacy-features/manager-tabs/MANAGER-08-datapads-files.md).
- The Conditions screen of [MANAGER-09](legacy-features/manager-tabs/MANAGER-09-infections.md) and the Characters screen of [MANAGER-01](legacy-features/manager-tabs/MANAGER-01-players-characters.md).
- The shared locale files and conventions of [SPEC-20](SPEC-20-language-and-localization.md) and [Localization conventions](../architecture/localization.md).

## Problems

### Print confirmation for one card

`items.confirmPrint`, `substances.confirmPrint` and `datapads.confirmPrint` always use the plural:

- English: "Print 1 new cards? Each card is a new copy with its own QR code."
- Italian: "Stampare 1 nuovi cartellini? Ogni cartellino è una nuova copia con il proprio codice QR."

When one card is printed, the text must use the singular.

### Clear-search button on the Conditions screen

The Conditions screen reuses `players.clearSearch`, "Back to the player's characters" ("Torna ai personaggi del giocatore"). The Conditions screen has no selected player: before a search it lists every character. The label must describe what the button does there, with its own key. The Characters screen keeps its current label.

### No shared way to write counted texts

The locale files hold one string per key. A text that changes with a count can only be split into ad hoc keys, chosen by hand in each application. Languages differ in how many forms they need: English and Italian need two, Polish needs more. Without a shared rule each application would pick forms its own way, and adding a language would mean changing code.

## Shared plural texts

### Key convention

A plural text is a group of keys `<base>.<form>`. The forms are the CLDR plural categories `zero`, `one`, `two`, `few`, `many` and `other`. For example `items.confirmPrint.one` and `items.confirmPrint.other`. Each form is a whole sentence, so other words can change with the count, not only the noun. `{0}` stands for the count.

A key is a plural form when its last part is one of those categories and English has `<base>.other`. A plural base must not also exist as a plain key.

### Required forms

- Every locale has `<base>.other`.
- Every locale has each form its language uses for the whole numbers 0 to 200, as reported by `Intl.PluralRules` for that language. English and Italian need `one` and `other`.
- A locale may add other forms of its language, such as Italian `many` for a million. A form its language never uses is an error.
- English sets the plural groups: every other locale has the same groups, but its own forms.

`Localization/validate.mjs` checks these rules.

### Picking a form

Each application asks for `<base>` with a count. The form for the count is picked by the language's plural rule. When the locale has no text for that form, its `.other` text is used. When the locale has no text for the group, English is used the same way.

- **Frontend:** `translatePlural(locale, key, count)` in `Frontend/src/i18n/messages.ts`, using the browser's built-in `Intl.PluralRules`.
- **Backend and Management application:** `LocalizationCatalog.TryGetPluralText(key, locale, count, out text)` in `Shared/SciFiLarpNetwork.Localization`. .NET has no built-in plural rules, so the catalog holds a rule per supported language: English and Italian use `one` for exactly 1 and `other` for every other count. An unsupported language uses the English rule. A new language adds its rule here, from the CLDR data.
- **Management application:** `IManagementLocalizer.TranslatePlural(key, locale, count)`.

The helpers pick the text; the caller fills in `{0}` with its locale-aware number formatting.

## Approved texts

| Key | English | Italian |
| --- | --- | --- |
| `items.confirmPrint.one`, `substances.confirmPrint.one`, `datapads.confirmPrint.one` | Print 1 new card? The card is a new copy with its own QR code. | Stampare 1 nuovo cartellino? Il cartellino è una nuova copia con il proprio codice QR. |
| `items.confirmPrint.other`, `substances.confirmPrint.other`, `datapads.confirmPrint.other` | Print {0} new cards? Each card is a new copy with its own QR code. | Stampare {0} nuovi cartellini? Ogni cartellino è una nuova copia con il proprio codice QR. |
| `conditions.clearSearch` | Show all characters | Mostra tutti i personaggi |

The `.one` texts write the number 1 as is, so they need no `{0}`. The old keys `items.confirmPrint`, `substances.confirmPrint` and `datapads.confirmPrint` are removed.

## Acceptance criteria

- Printing one item, substance or datapad card asks with the singular text in English and Italian; printing more asks with the plural text.
- The Conditions screen's clear-search button has a label of its own that fits that screen, in English and Italian. The Characters screen label is unchanged.
- The exact texts are approved by the user before implementation (approved 2026-12-05, see the table above).
- The Frontend, Backend and Management application can all pick a plural text through the shared helper, with the same forms and the same fallback.
- `Localization/validate.mjs` rejects a plural group without `.other`, a locale missing a required form, and a form its language does not use.
- The plural convention is documented in [Localization conventions](../architecture/localization.md).

## Verification

- Unit tests check the singular and plural print confirmations for each catalog, in both languages.
- A test checks that the Conditions screen's clear-search label uses its own key.
- Unit tests of the C# catalog and of the TypeScript helper check 0, 1 and 2 in English and Italian, Italian 1,000,000, an unknown key, and an unsupported locale (C# only). For Italian 1,000,000 the TypeScript helper picks `many` and falls back to `.other`; the C# rule picks `other` directly, so the case checks that both give the same text.
- Not tested with the shipped files: the C# `.other` fallback, because the en/it rules in `PluralRules` only pick `one` or `other`, which every group has; and the English fallback for a missing group, because the validator does not let a locale miss a group.
- Tests of the validator check each rejected case.
- The user checks both screens by hand in the running application.
- The wiki screenshots that show the changed texts are updated in English and Italian.
