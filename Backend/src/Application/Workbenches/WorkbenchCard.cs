namespace SciFiLarpNetwork.Backend.Application.Workbenches;

/// <param name="CardId">The scanned copy; one unit of the mix.</param>
/// <param name="Name">What the card is a copy of. Names are unique, so cards with the same name are the same input.</param>
public sealed record WorkbenchCard(Guid CardId, string Name);
