namespace SciFiLarpNetwork.Backend.Application.Mailbox;

/// <summary>One page of a mailbox view, newest first.</summary>
public sealed record MailboxPage<T>(IReadOnlyList<T> Items, int PageNumber, int PageCount, long TotalCount);
