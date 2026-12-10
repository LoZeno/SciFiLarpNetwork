using System.Text;
using System.Text.RegularExpressions;

namespace SciFiLarpNetwork.Backend.Infrastructure.Administration;

internal static class AdministratorCredentialRules
{
    private static readonly Regex UserNamePattern = new(
        "^[\\p{L}\\p{N}][\\p{L}\\p{N} ._@+-]{2,63}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));

    public static bool AreValid(string userName, string password) =>
        IsValidUserName(userName) && IsValidPassword(password);

    public static bool IsValidUserName(string userName)
    {
        if (string.IsNullOrWhiteSpace(userName))
        {
            return false;
        }

        var trimmed = userName.Trim();
        return trimmed.Length is >= 3 and <= 64 && UserNamePattern.IsMatch(trimmed);
    }

    public static bool IsValidPassword(string password) =>
        !string.IsNullOrWhiteSpace(password) && password.Length is >= 12 and <= 128;

    public static string NormalizeUserName(string userName)
    {
        var trimmed = userName.Trim();
        return Encoding.UTF8.GetString(
            Encoding.UTF8.GetBytes(trimmed.Normalize(NormalizationForm.FormKC))).ToUpperInvariant();
    }
}
