using SciFiLarpNetwork.Common.Localization;

namespace SciFiLarpNetwork.Management.Localization;

public sealed class JsonLocalizer(LocalizationCatalog catalog) : IManagementLocalizer
{
    public JsonLocalizer() : this(new LocalizationCatalog())
    {
    }

    public string Translate(string key, string locale)
    {
        return catalog.TryGetText(key, locale, out var value)
            ? value
            : catalog.GetText("common.unknownError", "en");
    }

    public string TranslatePlural(string key, string locale, long count)
    {
        return catalog.TryGetPluralText(key, locale, count, out var value)
            ? value
            : catalog.GetText("common.unknownError", "en");
    }
}
