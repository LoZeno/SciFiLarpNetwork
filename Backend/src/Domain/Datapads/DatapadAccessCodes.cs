using System.Security.Cryptography;

namespace SciFiLarpNetwork.Backend.Domain.Datapads;

/// <summary>
/// The short code that opens a datapad without scanning: 6–16 letters A–Z and digits, stored in upper case. It is printed
/// on the card and is not a secret.
/// </summary>
public static class DatapadAccessCodes
{
    public const int MinimumLength = 6;
    public const int MaximumLength = 16;
    public const int NewCodeLength = 8;

    /// <summary>How long a character's wrong codes count against it (WEBFORM-17).</summary>
    public static readonly TimeSpan WrongCodeWindow = TimeSpan.FromMinutes(1);

    private const string Characters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    /// <summary>The stored form: trimmed and upper-cased.</summary>
    public static string Normalize(string code) => code.Trim().ToUpperInvariant();

    public static bool IsValid(string? code) =>
        code is not null && Normalize(code) is var normalized &&
        normalized.Length is >= MinimumLength and <= MaximumLength &&
        normalized.All(character => Characters.Contains(character, StringComparison.Ordinal));

    public static string NewCode() => RandomNumberGenerator.GetString(Characters, NewCodeLength);
}
