using SciFiLarpNetwork.Backend.Application.Copies;

namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

/// <param name="Copy">The printed copy, active or not; <see langword="null"/> for a character card or an unknown code.</param>
/// <param name="IsKnown">Whether the code is on a card of any kind.</param>
internal sealed record ScannedCard(CopyReference? Copy, bool IsKnown);
