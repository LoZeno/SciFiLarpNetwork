using System.Security.Cryptography;

namespace SciFiLarpNetwork.Backend.Infrastructure.Secrets;

/// <summary>
/// Codes people read and type: characters from the letters and digits without the look-alikes 0, O, 1, I and L,
/// longer ones shown in groups of four joined by hyphens. Entry ignores case, spaces and hyphens.
/// </summary>
/// <param name="length">The number of code characters; a multiple of four for a code shown in groups.</param>
internal sealed class GroupedCodeText(int length)
{
    private const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
    private const int GroupLength = 4;

    /// <summary>Longer input is refused without being normalized.</summary>
    private const int MaximumInputLength = 64;

    /// <returns>A new code from a cryptographically secure random generator, without hyphens.</returns>
    public string Create() => new(RandomNumberGenerator.GetItems<char>(Alphabet, length));

    /// <returns><paramref name="number"/> written with the code characters as digits, without hyphens.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The number needs more characters than the code has.</exception>
    public string FromNumber(ulong number)
    {
        var digits = new char[length];
        var rest = number;
        for (var index = length - 1; index >= 0; index--)
        {
            (rest, var digit) = Math.DivRem(rest, (ulong)Alphabet.Length);
            digits[index] = Alphabet[(int)digit];
        }

        return rest == 0
            ? new string(digits)
            : throw new ArgumentOutOfRangeException(nameof(number), number, "The number does not fit in the code.");
    }

    /// <summary>The number <see cref="FromNumber"/> wrote as <paramref name="code"/>.</summary>
    /// <param name="code">A normalized code of at most twelve characters.</param>
    public static ulong ToNumber(string code) =>
        code.Aggregate(0UL, (number, character) => (number * (ulong)Alphabet.Length) + (ulong)Alphabet.IndexOf(character));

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
