namespace SciFiLarpNetwork.Backend.Api.Networks;

/// <param name="Themes">Every product-defined theme with its localized title, for network dialogs.</param>
/// <param name="HasDefault">Whether an enabled default network exists; clients warn when it does not.</param>
/// <param name="CharactersKeepingDefault">How many characters keep the current default network when the default moves,
/// for an open inbox, or a Storage that holds a folder or file (WEBFORM-08).</param>
public sealed record NetworkCollectionProperties(
    string Title,
    string Description,
    bool IncludesDisabled,
    bool HasDefault,
    int CharactersKeepingDefault,
    IReadOnlyList<NetworkThemeOption> Themes);
