namespace SciFiLarpNetwork.Management.Api.Messages;

/// <param name="Delivery">
/// <c>delivered</c>, <c>unknownInbox</c>, <c>archivedCharacter</c>, <c>closedInbox</c>, or <c>noCommonNetwork</c>.
/// </param>
internal sealed record RecipientCheckProperties(Guid InboxId, string Delivery);
