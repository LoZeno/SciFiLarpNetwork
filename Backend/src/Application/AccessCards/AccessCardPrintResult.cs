namespace SciFiLarpNetwork.Backend.Application.AccessCards;

/// <param name="Pdf">The printed cards; <see langword="null"/> unless <see cref="Outcome"/> is
/// <see cref="AccessCardOutcome.Succeeded"/>.</param>
/// <param name="UnknownCharacterIds">The requested identifiers that match no character.</param>
public sealed record AccessCardPrintResult(
    AccessCardOutcome Outcome,
    byte[]? Pdf,
    IReadOnlyList<Guid> UnknownCharacterIds)
{
    public static AccessCardPrintResult Success(byte[] pdf) => new(AccessCardOutcome.Succeeded, pdf, []);

    public static AccessCardPrintResult Failure(AccessCardOutcome outcome) => new(outcome, null, []);
}
