namespace SciFiLarpNetwork.Backend.Application.Copies;

/// <summary>Finds a printed copy of any kind by one of the two codes on its card.</summary>
public interface ICopyLookup
{
    /// <summary>
    /// The copy whose QR code is <paramref name="qrCode"/>, 32 lower-case hexadecimal digits; <see langword="null"/> when
    /// the text is not a QR code or no copy has it. Deactivated copies are found too.
    /// </summary>
    Task<CopyReference?> FindAsync(string qrCode, CancellationToken cancellationToken = default);

    /// <summary>
    /// The copy whose printed code is <paramref name="code"/>, the code people type when the QR code cannot be scanned;
    /// <see langword="null"/> when the text is not such a code or no copy has it. Case, spaces and hyphens do not matter.
    /// Deactivated copies are found too.
    /// </summary>
    Task<CopyReference?> FindByCodeAsync(string code, CancellationToken cancellationToken = default);
}
