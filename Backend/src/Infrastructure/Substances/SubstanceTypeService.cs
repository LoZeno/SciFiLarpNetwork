using JasperFx;
using Marten;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Events.SubstanceTypeEvents;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

internal sealed class SubstanceTypeService(AttributedSessionFactory sessions, TimeProvider timeProvider) : ISubstanceTypeService
{
    public async Task<IReadOnlyList<SubstanceTypeSummary>> GetSubstanceTypesAsync(bool includeArchived,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        IQueryable<SubstanceTypeDocument> types = query.Query<SubstanceTypeDocument>();
        if (!includeArchived)
        {
            types = types.Where(type => !type.IsArchived);
        }

        return (await types.ToListAsync(cancellationToken))
            .OrderBy(type => type.NormalizedName, StringComparer.Ordinal)
            .Select(ToSummary)
            .ToArray();
    }

    public async Task<SubstanceTypeSummary?> GetSubstanceTypeAsync(Guid substanceTypeId, CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<SubstanceTypeDocument>(substanceTypeId, cancellationToken) is { } type ? ToSummary(type) : null;
    }

    public async Task<SubstanceResult<SubstanceTypeSummary>> CreateSubstanceTypeAsync(string name, SubstanceRole role,
        CancellationToken cancellationToken = default)
    {
        if (!CatalogNames.IsValid(name))
        {
            return Failure(SubstanceOutcome.InvalidName);
        }

        if (!SubstanceTexts.IsValidRole(role))
        {
            return Failure(SubstanceOutcome.InvalidRole);
        }

        await using var session = sessions.OpenSession();
        var normalizedName = CatalogNames.Normalize(name);
        if (await IsNameUsedAsync(session, normalizedName, exceptId: null, cancellationToken))
        {
            return Failure(SubstanceOutcome.NameAlreadyUsed);
        }

        var substanceTypeId = Guid.NewGuid();
        session.Events.StartStream<SubstanceTypeDocument>(substanceTypeId,
            new SubstanceTypeCreated(substanceTypeId, name.Trim(), normalizedName, role, timeProvider.GetUtcNow()));
        return await SaveAsync(session, substanceTypeId, cancellationToken);
    }

    public async Task<SubstanceResult<SubstanceTypeSummary>> RenameSubstanceTypeAsync(Guid substanceTypeId, long expectedVersion,
        string name, CancellationToken cancellationToken = default)
    {
        if (!CatalogNames.IsValid(name))
        {
            return Failure(SubstanceOutcome.InvalidName);
        }

        await using var session = sessions.OpenSession();
        var (outcome, stream) =
            await session.FetchExpectedSubstanceAsync<SubstanceTypeDocument>(substanceTypeId, expectedVersion, cancellationToken);
        if (stream?.Aggregate is not { } current)
        {
            return Failure(outcome);
        }

        var normalizedName = CatalogNames.Normalize(name);
        if (await IsNameUsedAsync(session, normalizedName, substanceTypeId, cancellationToken))
        {
            return Failure(SubstanceOutcome.NameAlreadyUsed);
        }

        if (current.Name == name.Trim())
        {
            return SubstanceResult<SubstanceTypeSummary>.Success(ToSummary(current));
        }

        stream.AppendOne(new SubstanceTypeRenamed(substanceTypeId, name.Trim(), normalizedName, timeProvider.GetUtcNow()));
        return await SaveAsync(session, substanceTypeId, cancellationToken);
    }

    public Task<SubstanceResult<SubstanceTypeSummary>> ArchiveSubstanceTypeAsync(Guid substanceTypeId,
        CancellationToken cancellationToken = default) =>
        SetArchivedAsync(substanceTypeId, archived: true, cancellationToken);

    public Task<SubstanceResult<SubstanceTypeSummary>> UnarchiveSubstanceTypeAsync(Guid substanceTypeId,
        CancellationToken cancellationToken = default) =>
        SetArchivedAsync(substanceTypeId, archived: false, cancellationToken);

    private async Task<SubstanceResult<SubstanceTypeSummary>> SetArchivedAsync(Guid substanceTypeId, bool archived,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<SubstanceTypeDocument>(substanceTypeId, cancellationToken);
        if (stream.Aggregate is not { } current)
        {
            return Failure(SubstanceOutcome.NotFound);
        }

        if (current.IsArchived == archived)
        {
            return SubstanceResult<SubstanceTypeSummary>.Success(ToSummary(current));
        }

        var now = timeProvider.GetUtcNow();
        stream.AppendOne(archived
            ? new SubstanceTypeArchived(substanceTypeId, now)
            : new SubstanceTypeUnarchived(substanceTypeId, now));
        return await SaveAsync(session, substanceTypeId, cancellationToken);
    }

    private static Task<bool> IsNameUsedAsync(IQuerySession session, string normalizedName, Guid? exceptId,
        CancellationToken cancellationToken)
    {
        var sameName = session.Query<SubstanceTypeDocument>().Where(type => type.NormalizedName == normalizedName);
        return exceptId is { } excluded
            ? sameName.Where(type => type.Id != excluded).AnyAsync(cancellationToken)
            : sameName.AnyAsync(cancellationToken);
    }

    private static async Task<SubstanceResult<SubstanceTypeSummary>> SaveAsync(IDocumentSession session, Guid substanceTypeId,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!await session.TrySaveChangesAsync(cancellationToken))
            {
                return Failure(SubstanceOutcome.StaleVersion);
            }
        }
        catch (DocumentAlreadyExistsException)
        {
            // The unique index on NormalizedName rejects a concurrent command that claimed the same name.
            return Failure(SubstanceOutcome.NameAlreadyUsed);
        }

        // Once committed, a cancelled read-back must not look like a failed command.
        var saved = await session.LoadAsync<SubstanceTypeDocument>(substanceTypeId, CancellationToken.None);
        return SubstanceResult<SubstanceTypeSummary>.Success(ToSummary(saved!));
    }

    private static SubstanceResult<SubstanceTypeSummary> Failure(SubstanceOutcome outcome) =>
        SubstanceResult<SubstanceTypeSummary>.Failure(outcome);

    private static SubstanceTypeSummary ToSummary(SubstanceTypeDocument type) =>
        new(type.Id, type.Name, type.Role, type.IsArchived, type.Version);
}
