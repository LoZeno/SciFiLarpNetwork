using System.Reflection;
using System.Text.Json;

namespace SciFiLarpNetwork.Common.Localization;

public sealed class LocalizationCatalog
{
    private const string ResourcePrefix = "SciFiLarpNetwork.Common.Localization.";
    private readonly Dictionary<string, string> _english;
    private readonly Dictionary<string, string> _italian;

    public LocalizationCatalog()
    {
        var assembly = typeof(LocalizationCatalog).Assembly;
        _english = ReadLanguage(assembly, "en");
        _italian = ReadLanguage(assembly, "it");
    }

    public string GetText(string key, string locale)
    {
        if (TryGetText(key, locale, out var value))
        {
            return value;
        }

        throw new KeyNotFoundException($"The localization key '{key}' does not exist.");
    }

    public bool TryGetText(string key, string locale, out string value)
    {
        if (TranslationsFor(locale).TryGetValue(key, out value!))
        {
            return true;
        }

        return _english.TryGetValue(key, out value!);
    }

    /// <summary>
    /// Returns the form of the plural group <paramref name="key"/> that fits <paramref name="count"/> in
    /// <paramref name="locale"/>. A missing form falls back to the locale's <c>other</c> form, then to English.
    /// <c>{0}</c> is left for the caller to fill.
    /// </summary>
    /// <returns><see langword="false"/> when no language has the plural group.</returns>
    public bool TryGetPluralText(string key, string locale, long count, out string value)
    {
        var language = IsItalian(locale) ? "it" : "en";
        return TryGetPluralForm(TranslationsFor(locale), key, PluralRules.Select(language, count), out value)
            || TryGetPluralForm(_english, key, PluralRules.Select("en", count), out value);
    }

    private static bool TryGetPluralForm(Dictionary<string, string> translations, string key, string form, out string value) =>
        translations.TryGetValue($"{key}.{form}", out value!) || translations.TryGetValue($"{key}.other", out value!);

    private Dictionary<string, string> TranslationsFor(string locale) => IsItalian(locale) ? _italian : _english;

    private static bool IsItalian(string locale) => locale.Equals("it", StringComparison.OrdinalIgnoreCase);

    private static Dictionary<string, string> ReadLanguage(Assembly assembly, string language)
    {
        var resourceName = $"{ResourcePrefix}{language}.json";
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"The embedded localization resource '{resourceName}' is missing.");

        var values = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)
            ?? throw new InvalidOperationException($"The embedded localization resource '{resourceName}' is empty.");

        if (values.Any(entry => string.IsNullOrWhiteSpace(entry.Key) || string.IsNullOrWhiteSpace(entry.Value)))
        {
            throw new InvalidOperationException($"The embedded localization resource '{resourceName}' contains an empty key or value.");
        }

        return values;
    }
}
