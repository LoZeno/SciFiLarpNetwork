namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

/// <summary>
/// The result of a print, reprint or preview: the cards in print order, or why there are none. Exactly one of
/// <see cref="Cards"/>, <see cref="Failure"/> and <see cref="Refusal"/> is set.
/// </summary>
/// <param name="Refusal">The catalog's own refusal, from its <see cref="PrintRules{TSubject,TRefusal}"/>.</param>
/// <param name="UnknownIds">The unknown subjects or copies, for <see cref="CopyOutcome.UnknownSubjects"/> and
/// <see cref="CopyOutcome.UnknownCopies"/>.</param>
internal sealed record PrintOutcome<TSubject, TRefusal>(
    IReadOnlyList<PrintedCard<TSubject>>? Cards,
    CopyOutcome? Failure,
    TRefusal? Refusal,
    IReadOnlyList<Guid> UnknownIds)
    where TSubject : class
    where TRefusal : struct
{
    public static PrintOutcome<TSubject, TRefusal> Printed(IReadOnlyList<PrintedCard<TSubject>> cards) => new(cards, null, null, []);

    public static PrintOutcome<TSubject, TRefusal> Failed(CopyOutcome failure) => new(null, failure, null, []);

    public static PrintOutcome<TSubject, TRefusal> Unknown(CopyOutcome failure, IReadOnlyList<Guid> unknownIds) =>
        new(null, failure, null, unknownIds);

    public static PrintOutcome<TSubject, TRefusal> Refused(TRefusal refusal) => new(null, null, refusal, []);
}
