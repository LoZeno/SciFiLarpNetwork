namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

/// <summary>A copy's printed QR code is its identifier written as 32 lower-case hexadecimal digits.</summary>
internal static class CopyCodes
{
    public static string Format(Guid copyId) => copyId.ToString("N");

    /// <summary>The copy identifier of <paramref name="qrCode"/>; <see langword="null"/> unless it is exactly a printed code.</summary>
    public static Guid? Parse(string qrCode) =>
        Guid.TryParseExact(qrCode, "N", out var copyId) && Format(copyId) == qrCode ? copyId : null;
}
