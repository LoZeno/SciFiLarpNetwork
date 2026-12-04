using SciFiLarpNetwork.Backend.Domain.EventPrints;

namespace SciFiLarpNetwork.Backend.Infrastructure.EventPrints;

/// <summary>What the print list shows and sorts about a subject, read from its catalog.</summary>
/// <param name="Detail">The item or substance type name, or the datapad access code.</param>
internal sealed record EventPrintSubject(
    Guid Id,
    EventPrintGroup Group,
    string Name,
    string NormalizedName,
    string Detail,
    bool IsArchived);
