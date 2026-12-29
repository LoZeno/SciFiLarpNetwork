using SciFiLarpNetwork.Backend.Domain.Datapads;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

/// <summary>A character encrypted a datapad, or a folder or file in it (SPEC-67).</summary>
/// <param name="ItemId">The folder or file, or the datapad itself.</param>
/// <param name="ItemName">The name when it was encrypted, for the hacking log.</param>
/// <param name="PreviousLevel">The item's own level before.</param>
/// <param name="OpenItemIds">
/// The item and everything in it that was open to the character then. It stays open to them alone; what is left out was
/// locked for them and stays so.
/// </param>
/// <param name="PassedItemIds">
/// Those of <paramref name="OpenItemIds"/> that the character got past by a hack or by the gate rule, and not only thanks to
/// a level they gave themselves. Only the levels of these count for what is still locked inside.
/// </param>
public sealed record DatapadItemEncrypted(
    Guid DatapadId,
    HackingTarget Target,
    Guid ItemId,
    string ItemName,
    int PreviousLevel,
    int Level,
    Guid[] OpenItemIds,
    Guid[] PassedItemIds,
    DatapadPlayer Player,
    DateTimeOffset OccurredAtUtc);
