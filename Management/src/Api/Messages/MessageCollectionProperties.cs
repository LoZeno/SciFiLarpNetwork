namespace SciFiLarpNetwork.Management.Api.Messages;

internal sealed record MessageCollectionProperties(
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
