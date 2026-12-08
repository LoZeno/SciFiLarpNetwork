using System.Text;

namespace SciFiLarpNetwork.Management.ViewModels.Players;

/// <summary>Suggests inbox names from character names, for example <c>Vex Tarn</c> → <c>vex-tarn</c>.</summary>
public static class InboxNameSuggestions
{
    private const int MaximumLength = 32;

    /// <summary>
    /// Lower-cases the name, reduces accented letters to plain letters, turns each run of spaces and hyphens into one <c>-</c>, and drops every
    /// character an inbox name cannot have. The result can still be too short; the administrator fixes it.
    /// </summary>
    public static string FromCharacterName(string characterName)
    {
        var builder = new StringBuilder();
        foreach (var character in characterName.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (char.IsWhiteSpace(character) || character == '-')
            {
                AppendHyphen(builder);
            }
            else if (character is >= 'a' and <= 'z' or >= '0' and <= '9' or '.' or '_')
            {
                builder.Append(character);
            }
        }

        var suggestion = builder.ToString();
        return suggestion.Length > MaximumLength ? suggestion[..MaximumLength] : suggestion;
    }

    private static void AppendHyphen(StringBuilder builder)
    {
        if (builder.Length > 0 && builder[^1] != '-')
        {
            builder.Append('-');
        }
    }
}
