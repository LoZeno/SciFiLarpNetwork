namespace SciFiLarpNetwork.Backend.Domain.Hacking;

/// <summary>What the hacking settings give for one number, read as a difficulty, a hacking level or an encryption level.</summary>
/// <param name="RequiredHits">The hits needed at this difficulty.</param>
/// <param name="CooldownSeconds">The wait after a failure at this difficulty.</param>
/// <param name="DurationSeconds">The time to play with this effective hacking level.</param>
/// <param name="EncryptionKeys">The keys to press to give one file this encryption level.</param>
/// <param name="ShortestEncryptionSeconds">How long this encryption level takes at least for one file.</param>
/// <param name="SmallFolderSeconds">The same for a folder with <see cref="HackingPreview.SmallFolderFiles"/> files.</param>
/// <param name="LargeFolderSeconds">The same for a folder with <see cref="HackingPreview.LargeFolderFiles"/> files.</param>
public sealed record HackingPreviewRow(
    int Level,
    long RequiredHits,
    long CooldownSeconds,
    int DurationSeconds,
    long EncryptionKeys,
    long ShortestEncryptionSeconds,
    long SmallFolderSeconds,
    long LargeFolderSeconds);
