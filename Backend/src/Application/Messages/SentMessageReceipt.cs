namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>What a player learns about a sent message: that it was sent, and nothing about who it reached.</summary>
public sealed record SentMessageReceipt(Guid MessageId, DateTimeOffset SentAtUtc);
