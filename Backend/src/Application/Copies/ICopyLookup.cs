namespace SciFiLarpNetwork.Backend.Application.Copies;

/// <summary>Finds a printed copy of any kind by the QR code on its card.</summary>
public interface ICopyLookup
{
    /// <summary>
    /// The copy whose QR code is <paramref name="qrCode"/>, 32 lower-case hexadecimal digits; <see langword="null"/> when
    /// the text is not a QR code or no copy has it. Deactivated copies are found too.
    /// </summary>
    Task<CopyReference?> FindAsync(string qrCode, CancellationToken cancellationToken = default);
}
