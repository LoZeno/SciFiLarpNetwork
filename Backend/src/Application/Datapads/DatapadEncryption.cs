namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <param name="RequestId">Chosen by the client; the same encryption sent again returns the first result.</param>
/// <param name="ItemId">The folder or file, or the datapad itself.</param>
/// <param name="Version">The version of the item that the levels were read with.</param>
public sealed record DatapadEncryption(Guid RequestId, Guid OpeningId, Guid ItemId, int Level, long Version);
