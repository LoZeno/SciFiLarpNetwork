using System.Globalization;
using SciFiLarpNetwork.Backend.Infrastructure.Secrets;

namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

/// <summary>
/// The two codes on a copy's card, both made from its identifier. The QR code is the identifier written as 32 lower-case
/// hexadecimal digits. The printed code, for typing, holds the identifier's first 59 random bits; that is enough to tell
/// copies apart, and it needs no storage, so cards printed before it existed get it with a reprint.
/// </summary>
internal static class CopyCodes
{
    private const int IdLength = 32;

    /// <summary>The digits a printed code is made from, without the version digit at <see cref="VersionIndex"/>.</summary>
    private const int CodeDigits = 15;

    /// <summary>Random identifiers all have the same digit here.</summary>
    private const int VersionIndex = 12;

    private const string VersionDigit = "4";

    /// <summary>One bit fewer than the digits hold, so that every number fits in twelve code characters.</summary>
    private const int CodeBits = (CodeDigits * 4) - 1;

    private static readonly GroupedCodeText Text = new(12);

    public static string Format(Guid copyId) => copyId.ToString("N");

    /// <summary>The copy identifier of <paramref name="qrCode"/>; <see langword="null"/> unless it is exactly a printed QR code.</summary>
    public static Guid? Parse(string qrCode) =>
        Guid.TryParseExact(qrCode, "N", out var copyId) && Format(copyId) == qrCode ? copyId : null;

    /// <summary>The code to type of the card with <paramref name="qrCode"/>, for example <c>7KQM-3XFA-V9TR</c>.</summary>
    public static string PrintedCode(string qrCode) =>
        GroupedCodeText.Format(Text.FromNumber(
            ulong.Parse(qrCode[..(CodeDigits + 1)].Remove(VersionIndex, 1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture) >> 1));

    /// <summary>The copies <paramref name="printedCode"/> can stand for; <see langword="null"/> when it is not a printed code.</summary>
    public static CopyIdRange? ParsePrintedCode(string printedCode) =>
        Text.Normalize(printedCode) is { } code && GroupedCodeText.ToNumber(code) is var number && number >> CodeBits == 0
            ? new CopyIdRange(CopyId(number << 1, '0'), CopyId((number << 1) | 1, 'f'))
            : null;

    private static Guid CopyId(ulong digits, char filler) =>
        Guid.ParseExact(
            digits.ToString($"x{CodeDigits}", CultureInfo.InvariantCulture).Insert(VersionIndex, VersionDigit).PadRight(IdLength, filler),
            "N");
}
