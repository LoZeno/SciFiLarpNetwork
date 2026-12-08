namespace SciFiLarpNetwork.Backend.Infrastructure.Players;

/// <param name="ChangedId">The inbox, when the command changed it; otherwise <see langword="null"/>.</param>
/// <param name="Opened">Whether the inbox opened or reopened.</param>
internal sealed record InboxChange(Guid? ChangedId, bool Opened);
