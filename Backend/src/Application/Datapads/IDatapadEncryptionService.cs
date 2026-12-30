namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>
/// Players encrypting a read-write datapad they opened, or a folder or file in it (SPEC-67). It never gives the text of a
/// file. The caller checks that the character can encrypt.
/// </summary>
public interface IDatapadEncryptionService
{
    /// <returns>
    /// The levels for an item that is open to the character; <see cref="DatapadReaderOutcome.FileNotFound"/> for any other.
    /// </returns>
    Task<DatapadReaderResult<DatapadEncryptionLevels>> GetLevelsAsync(DatapadReader reader, Guid openingId, Guid itemId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Starts the encryption game of an item, whose terms and time count from then on (SPEC-73). Starting it again goes on with
    /// the same game, unless the item changed or holds more by then, or holds so much less that a new game is over sooner.
    /// Nothing starts when no level is left to give; the answer then has no choices and no game.
    /// </summary>
    /// <param name="played">
    /// How much of the started game the player has played, without the time away. It never counts as more than the time since
    /// the start, and only decides whether a new game is over sooner.
    /// </param>
    Task<DatapadReaderResult<DatapadEncryptionLevels>> StartAsync(DatapadReader reader, Guid openingId, Guid itemId,
        long version, TimeSpan played, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gives the item its new level. It then stays open to the character, and to nobody else without a hack. An item
    /// changed, removed or locked since its levels were read is <see cref="DatapadReaderOutcome.ChangedSinceRead"/>.
    /// </summary>
    Task<DatapadReaderResult<EncryptedDatapadItem>> EncryptAsync(DatapadReader reader, DatapadEncryption encryption,
        CancellationToken cancellationToken = default);
}
