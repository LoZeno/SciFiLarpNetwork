using System.Security.Cryptography;

namespace SciFiLarpNetwork.Backend.Infrastructure.Devices;

/// <summary>
/// Registration code text: 8 characters from the letters and digits without the look-alikes 0, O, 1, I and L, shown in
/// two groups of four. Entry ignores case, spaces and dashes.
/// </summary>
internal static class RegistrationCodeText
{
    private const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
    private const int Length = 8;
    private const int GroupLength = 4;

    /// <summary>Longer input is refused without being normalized.</summary>
    private const int MaximumInputLength = 64;

    public static string Create() => new(RandomNumberGenerator.GetItems<char>(Alphabet, Length));

    public static string Format(string code) => $"{code[..GroupLength]}-{code[GroupLength..]}";

    public static string? Normalize(string? input)
    {
        if (input is null || input.Length > MaximumInputLength)
        {
            return null;
        }

        var code = new string([.. input.Where(character => character is not (' ' or '-')).Select(char.ToUpperInvariant)]);
        return code.Length == Length && code.All(Alphabet.Contains) ? code : null;
    }
}
