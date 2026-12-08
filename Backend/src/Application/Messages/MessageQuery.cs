namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <param name="CharacterId">Keeps only the messages that reached one of this character's inboxes; <see langword="null"/> for all.</param>
/// <param name="InboxId">Keeps only the messages that reached this inbox; <see langword="null"/> for all.</param>
/// <param name="OnlyUndelivered">Keeps only the messages with at least one recipient they did not reach.</param>
/// <param name="PageNumber">The one-based page of <see cref="PageSize"/> messages, newest first.</param>
public sealed record MessageQuery(Guid? CharacterId, Guid? InboxId, bool OnlyUndelivered, int PageNumber)
{
    public const int PageSize = 50;
}
