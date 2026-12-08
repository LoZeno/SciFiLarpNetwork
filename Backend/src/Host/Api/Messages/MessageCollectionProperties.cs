namespace SciFiLarpNetwork.Backend.Api.Messages;

/// <param name="CharacterId">The character whose incoming messages are listed; <see langword="null"/> for all messages.</param>
/// <param name="InboxId">The inbox whose incoming messages are listed; <see langword="null"/> for all inboxes.</param>
/// <param name="OnlyUndelivered">Whether only messages with a recipient they did not reach are listed.</param>
/// <param name="MaximumRecipients">The most recipients one message can hold.</param>
/// <param name="MaximumMediaPerMessage">The most pictures and videos one body can place.</param>
public sealed record MessageCollectionProperties(
    string Title,
    string Description,
    Guid? CharacterId,
    Guid? InboxId,
    bool OnlyUndelivered,
    int PageNumber,
    int PageCount,
    long TotalCount,
    int MaximumRecipients,
    int MaximumTitleLength,
    int MaximumBodyLength,
    int MaximumMediaPerMessage);
