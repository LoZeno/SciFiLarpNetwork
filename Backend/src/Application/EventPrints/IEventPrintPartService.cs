using SciFiLarpNetwork.Backend.Domain.EventPrints;

namespace SciFiLarpNetwork.Backend.Application.EventPrints;

/// <summary>
/// Splits a group of an event's print list into files of at most 200 cards, from the list as it is now. Entries whose
/// subject is archived are left out. Saves nothing: the catalog print services print each part.
/// </summary>
public interface IEventPrintPartService
{
    /// <param name="part">The part number, from 1.</param>
    /// <param name="runId">The print run; the part's print identifier is made from it, the group and the part, so the
    /// same part of the same run always has the same print identifier. <see langword="null"/> for a preview.</param>
    Task<EventPrintResult<EventPrintPart>> GetPartAsync(
        Guid eventId,
        EventPrintGroup group,
        int part,
        Guid? runId,
        CancellationToken cancellationToken = default);
}
