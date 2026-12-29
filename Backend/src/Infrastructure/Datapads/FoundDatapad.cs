using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>A datapad found by a scanned or typed code, and the key that keeps it in reach.</summary>
internal sealed record FoundDatapad(DatapadDocument Datapad, DatapadKey Key);
