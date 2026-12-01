namespace SciFiLarpNetwork.Backend.Infrastructure.Catalogs;

/// <summary>What fetching a stream for an edit found; each catalog maps it to its own outcome.</summary>
internal enum EditFetch
{
    Found,
    NotFound,
    StaleVersion
}
