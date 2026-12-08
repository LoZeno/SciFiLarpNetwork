namespace SciFiLarpNetwork.Backend.Domain.Inboxes;

/// <summary>
/// Inbox names: 3–32 lower-case letters <c>a</c>–<c>z</c>, digits, <c>-</c>, <c>.</c>, and <c>_</c>, with no spaces.
/// Input is trimmed and lower-cased before it is checked.
/// </summary>
public static class InboxNames
{
    public const int MinimumLength = 3;
    public const int MaximumLength = 32;

    public static bool IsValid(string? name)
    {
        if (name is null)
        {
            return false;
        }

        var normalized = Normalize(name);
        return normalized.Length is >= MinimumLength and <= MaximumLength &&
               normalized.All(character => character is >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '.' or '_');
    }

    public static string Normalize(string name) => name.Trim().ToLowerInvariant();
}
