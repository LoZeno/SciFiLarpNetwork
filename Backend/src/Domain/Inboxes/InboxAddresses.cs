using System.Diagnostics.CodeAnalysis;
using SciFiLarpNetwork.Backend.Domain.Networks;

namespace SciFiLarpNetwork.Backend.Domain.Inboxes;

/// <summary>
/// Inbox addresses: <c>#</c>, an inbox name, <c>@</c>, and a network code, with no spaces. The <c>#</c> sets galactic
/// messages apart from planet-bound email. Input is trimmed and is not case-sensitive.
/// </summary>
public static class InboxAddresses
{
    public const char Prefix = '#';
    public const char Separator = '@';

    public static string Format(string inboxName, string networkCode) => $"{Prefix}{inboxName}{Separator}{networkCode}";

    /// <returns><see langword="false"/> when the text is not a well-formed address.</returns>
    public static bool TryParse(string? text, [NotNullWhen(true)] out InboxAddress? address)
    {
        address = null;
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed[0] != Prefix || trimmed.Any(char.IsWhiteSpace))
        {
            return false;
        }

        var parts = trimmed[1..].Split(Separator);
        if (parts.Length != 2 || !InboxNames.IsValid(parts[0]) || !NetworkCodes.IsValid(parts[1]))
        {
            return false;
        }

        address = new InboxAddress(InboxNames.Normalize(parts[0]), NetworkCodes.Normalize(parts[1]));
        return true;
    }
}
