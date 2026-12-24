namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <summary>That a message was sent, and nothing about who it reached.</summary>
public sealed record SentMessageProperties(Guid MessageId, DateTimeOffset SentAtUtc);
