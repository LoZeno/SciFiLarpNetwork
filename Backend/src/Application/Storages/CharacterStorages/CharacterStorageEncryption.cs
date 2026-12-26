namespace SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;

/// <summary>One encryption of a folder or file.</summary>
/// <param name="HelperNumber"><see langword="null"/> when the helper is not a known character.</param>
/// <param name="HelperName"><see langword="null"/> when the helper is not a known character.</param>
public sealed record CharacterStorageEncryption(
    Guid HelperCharacterId,
    int? HelperNumber,
    string? HelperName,
    int Level,
    DateTimeOffset EncryptedAtUtc);
