namespace SciFiLarpNetwork.Backend.Domain.Copies;

/// <summary>
/// The QR code printed on a copy's card, as players send it: 32 hexadecimal digits, scanned or typed by a scanner that
/// works as a keyboard. Its length tells it apart from the shorter codes made to be typed.
/// </summary>
public static class CopyQrCodes
{
    public const int Length = 32;

    /// <summary>The printed form, trimmed and in lower case; <see langword="null"/> when the text is not a QR code.</summary>
    public static string? Normalize(string? text) =>
        text?.Trim() is { Length: Length } code && code.All(char.IsAsciiHexDigit) ? code.ToLowerInvariant() : null;
}
