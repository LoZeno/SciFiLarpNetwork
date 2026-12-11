using System.Security.Cryptography;

namespace SciFiLarpNetwork.Backend.Infrastructure.Secrets;

/// <summary>
/// Codes people read and type: random characters from the letters and digits without the look-alikes 0, O, 1, I and L,
/// shown in groups of four joined by hyphens. Entry ignores case, spaces and hyphens.
/// </summary>
/// <param name="length">The number of code characters, a multiple of four.</param>
internal sealed class GroupedCodeText(int length)
{
    private const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
    private const int GroupLength = 4;

    /// <summary>Longer input is refused without being normalized.</summary>
    private const int MaximumInputLength = 64;

    /// <returns>A new code from a cryptographically secure random generator, without hyphens.</returns>
    public string Create() => new(RandomNumberGenerator.GetItems<char>(Alphabet, length));

    public static string Format(string code) => string.Join('-', code.Chunk(GroupLength).Select(group => new string(group)));

    /// <returns>The code in upper case without separators, or <see langword="null"/> when <paramref name="input"/> is
    /// not a code of this length.</returns>
    public string? Normalize(string? input)
    {
        if (input is null || input.Length > MaximumInputLength)
        {
            return null;
        }

        var code = new string([.. input.Where(character => character is not (' ' or '-')).Select(char.ToUpperInvariant)]);
        return code.Length == length && code.All(Alphabet.Contains) ? code : null;
    }
}
