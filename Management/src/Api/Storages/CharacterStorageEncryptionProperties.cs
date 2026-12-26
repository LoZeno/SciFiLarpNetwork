namespace SciFiLarpNetwork.Management.Api.Storages;

/// <summary>One encryption of a folder or file.</summary>
/// <param name="HelperNumber"><see langword="null"/>, like the name, when the helper is not a known character.</param>
internal sealed record CharacterStorageEncryptionProperties(
    int? HelperNumber,
    string? HelperName,
    int Level,
    DateTimeOffset EncryptedAtUtc);
