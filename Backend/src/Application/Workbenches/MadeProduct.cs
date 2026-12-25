using SciFiLarpNetwork.Backend.Application.Substances;

namespace SciFiLarpNetwork.Backend.Application.Workbenches;

/// <param name="Substance">What was made, as players may know it.</param>
public sealed record MadeProduct(string PickupCode, IdentifiedSubstance Substance);
