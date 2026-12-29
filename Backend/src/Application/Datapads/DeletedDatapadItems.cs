namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <param name="Items">The deleted folders and files, last deleted first.</param>
public sealed record DeletedDatapadItems(Guid DatapadId, IReadOnlyList<DeletedDatapadItem> Items);
