namespace SciFiLarpNetwork.Backend.Application.Items;

/// <param name="Item">Set only when <paramref name="Outcome"/> is <see cref="ItemIdentificationOutcome.Succeeded"/>.</param>
public sealed record ItemIdentificationResult(ItemIdentificationOutcome Outcome, IdentifiedItem? Item);
