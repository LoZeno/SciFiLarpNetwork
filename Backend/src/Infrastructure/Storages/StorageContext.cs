using Marten;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages;

/// <summary>What a Storage command decides on.</summary>
/// <param name="Session">The command's session, for media the command places.</param>
/// <param name="StreamId">The Storage's stream.</param>
/// <param name="Storage">The Storage as it is now; <see langword="null"/> when it was never used.</param>
internal sealed record StorageContext(IDocumentSession Session, Guid StreamId, StorageDocument? Storage);
