using SciFiLarpNetwork.Backend.Application.Copies;
using SciFiLarpNetwork.Backend.Domain.EventPrints;

namespace SciFiLarpNetwork.Backend.Application.EventPrints;

/// <summary>One file of a group's print: the subjects and copies to print, in name order.</summary>
/// <param name="PrintId">The print identifier made from the run; <see langword="null"/> for a preview.</param>
public sealed record EventPrintPart(
    Guid EventId,
    EventPrintGroup Group,
    int Part,
    int PartCount,
    Guid? PrintId,
    IReadOnlyList<PrintLine> Lines);
