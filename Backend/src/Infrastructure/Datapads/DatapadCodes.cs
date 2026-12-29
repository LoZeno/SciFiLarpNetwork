using Marten;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Datapads;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>Finds the datapad of a scanned card or a typed access code, by the rules of WEBFORM-17.</summary>
internal sealed class DatapadCodes(WrongAccessCodeLimit wrongCodes, ScannedCards cards)
{
    /// <param name="characterId">Who scanned or typed the code; wrong typed codes count for them.</param>
    public Task<DatapadReaderResult<FoundDatapad>> FindAsync(IQuerySession session, Guid characterId, string? code,
        CancellationToken cancellationToken) =>
        CopyQrCodes.Normalize(code) is { } qrCode ? FindByCardAsync(session, qrCode, cancellationToken)
        : DatapadAccessCodes.IsValid(code)
            ? FindByAccessCodeAsync(session, characterId, DatapadAccessCodes.Normalize(code!), cancellationToken)
        : Task.FromResult(Failure(DatapadReaderOutcome.CodeNotRecognized));

    /// <summary>QR codes are too long to guess, so they are never limited.</summary>
    private async Task<DatapadReaderResult<FoundDatapad>> FindByCardAsync(IQuerySession session, string qrCode,
        CancellationToken cancellationToken)
    {
        var card = await cards.FindAsync(qrCode, cancellationToken);
        if (card.Copy is not { Kind: CopySubjectKind.Datapad } copy)
        {
            return Failure(card.IsKnown ? DatapadReaderOutcome.NotADatapad : DatapadReaderOutcome.CodeNotRecognized);
        }

        return copy.IsActive && await session.LoadAsync<DatapadDocument>(copy.SubjectId, cancellationToken) is { } datapad
            ? Success(datapad, accessCode: null, copy.CopyId)
            : Failure(DatapadReaderOutcome.NoLongerWorks);
    }

    private async Task<DatapadReaderResult<FoundDatapad>> FindByAccessCodeAsync(IQuerySession session, Guid characterId,
        string accessCode, CancellationToken cancellationToken)
    {
        var datapad = await session.Query<DatapadDocument>()
            .FirstOrDefaultAsync(datapad => datapad.AccessCode == accessCode, cancellationToken);
        if (wrongCodes.WaitFor(characterId, isKnownCode: datapad is not null) is { } wait)
        {
            return new DatapadReaderResult<FoundDatapad>(DatapadReaderOutcome.TooManyAttempts, null, wait);
        }

        return datapad is null
            ? Failure(DatapadReaderOutcome.CodeNotRecognized)
            : Success(datapad, accessCode, copyId: null);
    }

    private static DatapadReaderResult<FoundDatapad> Success(DatapadDocument datapad, string? accessCode, Guid? copyId) =>
        new(DatapadReaderOutcome.Succeeded, new FoundDatapad(datapad, new DatapadKey(datapad.Id, accessCode, copyId)));

    private static DatapadReaderResult<FoundDatapad> Failure(DatapadReaderOutcome outcome) => new(outcome, null);
}
