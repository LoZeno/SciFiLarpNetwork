namespace SciFiLarpNetwork.Backend.Domain.Media;

public static class MediaTexts
{
    public const int MaximumNameLength = 128;

    /// <summary>A media name is 1–128 characters after trimming, without control characters.</summary>
    public static bool IsValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Trim() is var trimmed &&
        trimmed.Length <= MaximumNameLength && !trimmed.Any(char.IsControl);
}
