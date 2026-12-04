using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Application.EventPrints;

/// <summary>
/// The subjects to print for an event and their copies. The list changes only while the event is Open; it never
/// changes the catalogs.
/// </summary>
public interface IEventPrintListService
{
    /// <returns><see langword="null"/> when the event does not exist.</returns>
    Task<EventPrintListSummary?> GetPrintListAsync(Guid eventId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a subject that is not archived with 1 to 50 copies, or replaces the copies of a subject already on the list.
    /// </summary>
    Task<EventPrintResult<EventPrintListSummary>> SetEntryAsync(
        Guid eventId,
        CopySubjectKind kind,
        Guid subjectId,
        int copies,
        CancellationToken cancellationToken = default);

    Task<EventPrintResult<EventPrintListSummary>> RemoveEntryAsync(
        Guid eventId,
        CopySubjectKind kind,
        Guid subjectId,
        CancellationToken cancellationToken = default);
}
