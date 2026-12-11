namespace SciFiLarpNetwork.Backend.Application.Devices;

/// <summary>
/// Issues and cancels one-time registration codes. A code registers one device for the networks chosen when it was
/// issued, lasts <see cref="RegistrationCodeRules.Lifetime"/>, and is recorded under the administrator who issued it.
/// </summary>
public interface IRegistrationCodeService
{
    /// <summary>
    /// Issues a code for <paramref name="networkIds"/>, which must be at least one known, enabled network, none repeated.
    /// The code text is returned once; the server keeps only its hash.
    /// </summary>
    Task<RegistrationCodeIssueResult> IssueAsync(
        IReadOnlyList<Guid> networkIds,
        CancellationToken cancellationToken = default);

    /// <summary>The codes not yet used, cancelled or expired, soonest to expire first.</summary>
    Task<IReadOnlyList<RegistrationCodeSummary>> GetUnusedCodesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Cancels an unused code. Reports <see cref="DeviceOutcome.CodeUnknown"/>, <see cref="DeviceOutcome.CodeUsed"/> or
    /// <see cref="DeviceOutcome.CodeExpired"/> when the code can no longer be cancelled.
    /// </summary>
    Task<DeviceOutcome> CancelAsync(Guid codeId, CancellationToken cancellationToken = default);
}
