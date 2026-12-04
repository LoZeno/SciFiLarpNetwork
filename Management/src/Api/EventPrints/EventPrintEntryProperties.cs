namespace SciFiLarpNetwork.Management.Api.EventPrints;

/// <param name="Kind">The subject's kind: <c>item</c>, <c>substance</c> or <c>datapad</c>.</param>
/// <param name="Detail">The type name of an item or substance, or the access code of a datapad.</param>
/// <param name="IsArchived">The subject was archived after it was added, so prints leave it out.</param>
internal sealed record EventPrintEntryProperties(
    string Kind,
    Guid SubjectId,
    string Name,
    string Detail,
    int Copies,
    bool IsArchived);
