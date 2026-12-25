namespace SciFiLarpNetwork.Backend.Domain.Conditions;

/// <summary>
/// The short codes on fictional samples, such as a vial labelled <c>XK42</c> (WEBFORM-06): 3–16 letters A–Z and digits,
/// stored in upper case. Each code points to one condition.
/// </summary>
public static class SampleCodes
{
    public const int MinimumLength = 3;
    public const int MaximumLength = 16;

    /// <summary>The stored form: trimmed and upper-cased.</summary>
    public static string Normalize(string code) => code.Trim().ToUpperInvariant();

    public static bool IsValid(string? code) =>
        code is not null && Normalize(code) is { Length: >= MinimumLength and <= MaximumLength } normalized &&
        normalized.All(char.IsAsciiLetterOrDigit);
}
