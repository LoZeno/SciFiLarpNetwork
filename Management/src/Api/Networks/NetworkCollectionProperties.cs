namespace SciFiLarpNetwork.Management.Api.Networks;

internal sealed record NetworkCollectionProperties(
    bool HasDefault,
    int CharactersKeepingDefault,
    IReadOnlyList<NetworkThemeProperties> Themes);
