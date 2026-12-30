using SciFiLarpNetwork.Backend.Domain.Encryption;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

/// <summary>The encryption game one character started for one item as it was.</summary>
public sealed record DatapadEncryptionGameDocument(Guid Id, EncryptionGame Game, DateTimeOffset StartedAtUtc)
{
    /// <summary>The stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
