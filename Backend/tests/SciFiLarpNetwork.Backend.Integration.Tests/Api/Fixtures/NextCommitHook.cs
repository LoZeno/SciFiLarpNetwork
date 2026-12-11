using Marten;
using Marten.Services;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

/// <summary>
/// Runs an action once, right after the next commit that appends an event of type <c>T</c>, so a test can act in the
/// moment between a committed write and the code that follows it (Marten "Listening for Document Store Events").
/// Other commits, such as the host's background work, are ignored.
/// </summary>
public sealed class NextCommitHook : DocumentSessionListenerBase
{
    private (Func<object, bool> Matches, Action Act)? _armed;

    private (Func<object, bool> Matches, Exception Failure)? _failing;

    private (Func<object, bool> Matches, Func<Task> Act)? _beforeSave;

    public void ArmAfter<T>(Action act) => _armed = (data => data is T, act);

    /// <summary>
    /// Runs <paramref name="act"/> once, just before the next save that appends an event of type <c>T</c> is written,
    /// so a test can change what that save read in the moment between its reads and its commit.
    /// </summary>
    public void ArmBeforeSaveOf<T>(Func<Task> act) => _beforeSave = (data => data is T, act);

    /// <summary>
    /// Makes the next save that appends an event of type <c>T</c> throw before anything is written, as a failed
    /// append would (Marten "Listening for Document Store Events", <c>BeforeSaveChangesAsync</c>).
    /// </summary>
    /// <param name="failure">What the save throws; by default an <see cref="InvalidOperationException"/>.</param>
    public void FailNextSaveOf<T>(Exception? failure = null) =>
        _failing = (data => data is T, failure ?? new InvalidOperationException("The test made this save fail."));

    /// <summary>Drops actions that never ran, so they cannot fire in a later test.</summary>
    public void Disarm()
    {
        _armed = null;
        _failing = null;
        _beforeSave = null;
    }

    public override async Task BeforeSaveChangesAsync(IDocumentSession session, CancellationToken token)
    {
        if (_failing is { } failing && Appends(session, failing.Matches))
        {
            _failing = null;
            throw failing.Failure;
        }

        if (_beforeSave is { } beforeSave && Appends(session, beforeSave.Matches))
        {
            _beforeSave = null;
            await beforeSave.Act();
        }
    }

    private static bool Appends(IDocumentSession session, Func<object, bool> matches) =>
        session.PendingChanges.Streams().SelectMany(stream => stream.Events).Any(e => matches(e.Data));

    public override Task AfterCommitAsync(IDocumentSession session, IChangeSet commit, CancellationToken token)
    {
        if (_armed is { } armed && commit.GetEvents().Any(e => armed.Matches(e.Data)))
        {
            _armed = null;
            armed.Act();
        }

        return Task.CompletedTask;
    }
}
