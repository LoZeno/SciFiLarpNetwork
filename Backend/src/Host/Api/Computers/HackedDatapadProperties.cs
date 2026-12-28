namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <param name="DatapadId">What a challenge against the datapad itself is started on.</param>
/// <param name="IsProtected">Whether the character has to hack the datapad; it then lists no folders or files.</param>
/// <param name="IsReadWrite">Whether players may delete what is open to them, on the Datapads screen (SPEC-66).</param>
/// <param name="Level">The level of the lock; <see langword="null"/> when it is open, or when levels are not shown to
/// hackers.</param>
public sealed record HackedDatapadProperties(Guid OpeningId, Guid DatapadId, string Name, bool IsProtected, bool IsReadWrite,
    int? Level);
