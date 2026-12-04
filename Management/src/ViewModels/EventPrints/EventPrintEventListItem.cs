namespace SciFiLarpNetwork.Management.ViewModels.EventPrints;

/// <param name="PrintListHref">The event's print list, as the event list advertises it.</param>
/// <param name="DisplayName">The running number, name, dates and status, as on the Events screen.</param>
public sealed record EventPrintEventListItem(Guid EventId, string PrintListHref, string DisplayName);
