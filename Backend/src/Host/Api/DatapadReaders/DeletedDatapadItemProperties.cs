namespace SciFiLarpNetwork.Backend.Api.DatapadReaders;

/// <param name="ItemId">The folder or file the player deleted.</param>
public sealed record DeletedDatapadItemProperties(Guid ItemId);
