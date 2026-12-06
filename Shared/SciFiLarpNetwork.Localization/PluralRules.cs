namespace SciFiLarpNetwork.Common.Localization;

/// <summary>
/// The CLDR plural rule of each supported language, because .NET has no built-in plural rules.
/// A new language adds its rule here, taken from the CLDR plural rules data.
/// </summary>
internal static class PluralRules
{
    private static readonly Func<long, string> OneOrOther = count => count == 1 ? "one" : "other";

    private static readonly Dictionary<string, Func<long, string>> RulesByLanguage = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en"] = OneOrOther,
        ["it"] = OneOrOther,
    };

    public static string Select(string language, long count) =>
        RulesByLanguage.GetValueOrDefault(language, OneOrOther)(count);
}
