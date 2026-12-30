namespace SciFiLarpNetwork.Management.Api.GameSettings;

/// <summary>What the values give for one difficulty, hacking level or encryption level, as the API worked it out.</summary>
internal sealed record HackingPreviewLevel(
    int Level,
    long RequiredHits,
    long CooldownSeconds,
    int DurationSeconds,
    long EncryptionKeys,
    long ShortestEncryptionSeconds,
    long SmallFolderSeconds,
    long LargeFolderSeconds);
