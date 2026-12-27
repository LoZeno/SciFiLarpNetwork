using SciFiLarpNetwork.Backend.Domain.Items;
using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Domain.CardIdentifications;

/// <summary>What is on a card, as it was when its identification started; exactly one of the two is set.</summary>
public sealed record IdentifiedCard(IdentifiedItem? Item = null, IdentifiedSubstance? Substance = null);
