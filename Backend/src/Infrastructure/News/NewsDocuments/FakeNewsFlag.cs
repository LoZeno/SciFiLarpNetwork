namespace SciFiLarpNetwork.Backend.Infrastructure.News.NewsDocuments;

/// <summary>The mark that a story was proved fake. Only an administrator takes it away.</summary>
public sealed record FakeNewsFlag(Guid CharacterId, DateTimeOffset FlaggedAtUtc);
