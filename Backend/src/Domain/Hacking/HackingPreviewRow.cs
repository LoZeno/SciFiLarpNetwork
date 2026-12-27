namespace SciFiLarpNetwork.Backend.Domain.Hacking;

/// <summary>What the hacking settings give for one number, read as a difficulty, a hacking level or an encryption level.</summary>
/// <param name="RequiredHits">The hits needed at this difficulty.</param>
/// <param name="CooldownSeconds">The wait after a failure at this difficulty.</param>
/// <param name="DurationSeconds">The time to play with this effective hacking level.</param>
/// <param name="EncryptionKeys">The keys to press for this encryption level.</param>
/// <param name="ShortestEncryptionSeconds">How long this encryption level takes at least.</param>
public sealed record HackingPreviewRow(
    int Level,
    long RequiredHits,
    long CooldownSeconds,
    int DurationSeconds,
    long EncryptionKeys,
    long ShortestEncryptionSeconds);
