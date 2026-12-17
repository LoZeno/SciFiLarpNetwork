using SciFiLarpNetwork.Backend.Application.Players.Refusals;

namespace SciFiLarpNetwork.Backend.Infrastructure.Players;

/// <summary>An unmet prerequisite, before its entries are named: the character has none of the entries.</summary>
internal sealed record UnmetGroup(RefusalEntryKind Kind, IReadOnlyList<Guid> EntryIds);
