namespace SciFiLarpNetwork.Management.Localization;

public interface IManagementLocalizer
{
    string Translate(string key, string locale);

    /// <summary>
    /// Returns the form of the plural group <paramref name="key"/> that fits <paramref name="count"/>, with
    /// <c>{0}</c> left for the caller to fill.
    /// </summary>
    string TranslatePlural(string key, string locale, long count);
}
