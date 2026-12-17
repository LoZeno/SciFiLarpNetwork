using System.Globalization;
using System.Text;

namespace SciFiLarpNetwork.Backend.Domain.NetworkSignIn;

/// <summary>Rules for a character's own username and password (SPEC-45).</summary>
public static class SignInCredentialRules
{
    public const int MinimumUserNameLength = 3;
    public const int MaximumUserNameLength = 32;
    public const int MinimumPasswordLength = 8;
    public const int MaximumPasswordLength = 128;

    /// <summary>
    /// 3–32 characters after trimming. Control and invisible characters are refused, because two usernames that look
    /// the same would otherwise both be allowed.
    /// </summary>
    public static bool IsValidUserName(string? userName) =>
        userName?.Trim() is { Length: >= MinimumUserNameLength and <= MaximumUserNameLength } trimmed &&
        trimmed.EnumerateRunes().All(IsVisible);

    public static bool IsValidPassword(string? password) =>
        password is { Length: >= MinimumPasswordLength and <= MaximumPasswordLength };

    /// <summary>The form used for uniqueness and sign-in: trimmed, Unicode compatibility-normalized, and upper-cased.</summary>
    public static string NormalizeUserName(string userName) =>
        userName.Trim().Normalize(NormalizationForm.FormKC).ToUpperInvariant();

    /// <summary>Half of a surrogate pair is read as the replacement character; it cannot be normalized.</summary>
    private static bool IsVisible(Rune rune) =>
        rune != Rune.ReplacementChar &&
        Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.Control or UnicodeCategory.Format or
            UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.OtherNotAssigned);
}
