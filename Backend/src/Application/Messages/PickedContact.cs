namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>A contact picked as a recipient because it follows an inbox.</summary>
/// <param name="LinkVersion">The contact's link version the draft showed.</param>
public sealed record PickedContact(Guid ContactId, long LinkVersion);
