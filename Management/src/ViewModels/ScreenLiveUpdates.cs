using System.Diagnostics;

namespace SciFiLarpNetwork.Management.ViewModels;

/// <summary>
/// The live updates of one open screen: it listens once, says when the updates are interrupted or unavailable, and asks
/// the screen to reload what it shows. A reload asked for while the user's own load or action runs waits for it, so it
/// cannot replace what the user asked for.
/// </summary>
/// <param name="interruptedKey">The text shown while the connection is retrying.</param>
/// <param name="unavailableKey">The text shown when there are no live updates.</param>
/// <param name="noteChanged">Runs when <see cref="NoteKey"/> or <see cref="ReloadFailure"/> changes.</param>
/// <param name="reload">Reloads what the screen shows; it must first ask <see cref="MayReload"/>.</param>
internal sealed class ScreenLiveUpdates(string interruptedKey, string unavailableKey, Action noteChanged, Action reload) : IDisposable
{
    private SynchronizationContext? _uiContext;
    private IAsyncDisposable? _connection;
    private bool _isListening;
    private bool _isDisposed;
    private bool _reloadPending;
    private int _userOperations;
    private int _loads;

    /// <summary>The text that explains why live updates are missing, or <see langword="null"/> while they work.</summary>
    public string? NoteKey { get; private set; }

    /// <summary>Why the last live reload failed, or <see langword="null"/> once the screen has loaded since.</summary>
    public Exception? ReloadFailure { get; private set; }

    /// <summary>
    /// Starts listening once, when the screen's resource advertises live updates at <paramref name="href"/>. Without
    /// them the screen still works and shows the note.
    /// </summary>
    public async Task StartAsync(string? href, Func<string, Task<IAsyncDisposable>> listen)
    {
        if (_isListening || _isDisposed || href is null)
        {
            return;
        }

        _isListening = true;
        _uiContext = SynchronizationContext.Current;
        try
        {
            var connection = await listen(href);
            if (_isDisposed)
            {
                await CloseAsync(connection);
                return;
            }

            _connection = connection;
            ShowNote(null);
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            Trace.TraceWarning("Live updates are unavailable: {0}", failure);
            _isListening = false;
            ShowNote(unavailableKey);
        }
    }

    /// <summary>Reloads the screen because of a live notice.</summary>
    public Task RequestReloadAsync()
    {
        OnScreen(reload);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Notices sent while the connection was down are lost, so the screen is loaded again; the interruption note, if it
    /// is still shown, goes away.
    /// </summary>
    public Task OnReconnectedAsync()
    {
        OnScreen(() =>
        {
            if (NoteKey == interruptedKey)
            {
                ShowNote(null);
            }

            reload();
        });
        return Task.CompletedTask;
    }

    /// <summary>
    /// Says that live updates stopped. While the connection is still retrying the note says so; once it has stopped
    /// for good the connection is released, so the next load of the screen listens again.
    /// </summary>
    public Task OnConnectionLostAsync(bool stillRetrying)
    {
        OnScreen(() =>
        {
            if (_isDisposed)
            {
                return;
            }

            ShowNote(stillRetrying ? interruptedKey : unavailableKey);
            if (!stillRetrying)
            {
                _isListening = false;
                ReleaseConnection();
            }
        });
        return Task.CompletedTask;
    }

    /// <summary>Runs the user's own load or action, holding back live reloads until every one of them has ended.</summary>
    public async Task HoldReloadsAsync(Func<Task> operation)
    {
        _userOperations++;
        try
        {
            await operation();
        }
        finally
        {
            if (--_userOperations == 0 && _reloadPending)
            {
                _reloadPending = false;
                reload();
            }
        }
    }

    /// <summary>
    /// Whether a live reload may run now. While the user's own load or action runs it may not, and is asked for again
    /// afterwards; once the screen is closed it never may.
    /// </summary>
    public bool MayReload()
    {
        if (_isDisposed)
        {
            return false;
        }

        _reloadPending = _userOperations > 0;
        return !_reloadPending;
    }

    /// <summary>
    /// Runs a live reload. Its failure is kept for the note, unless a newer load was shown meanwhile, and does not
    /// replace the status message, which may still tell what the user's last action did.
    /// </summary>
    /// <param name="load">Loads what the screen shows and calls <see cref="OnLoaded"/> once it is shown.</param>
    /// <param name="isExpected">Whether the screen can tell the user about the failure.</param>
    /// <param name="onFailed">Runs for every expected failure, also one that is not kept.</param>
    public async Task ReloadAsync(Func<Task> load, Func<Exception, bool> isExpected, Action<Exception> onFailed)
    {
        var loads = _loads;
        try
        {
            await load();
        }
        catch (Exception failure) when (isExpected(failure))
        {
            onFailed(failure);
            if (loads == _loads)
            {
                ReloadFailure = failure;
                noteChanged();
            }
        }
    }

    /// <summary>The screen shows a new load, so an earlier failed live reload no longer matters.</summary>
    public void OnLoaded()
    {
        _loads++;
        if (ReloadFailure is not null)
        {
            ReloadFailure = null;
            noteChanged();
        }
    }

    /// <summary>Stops listening. The connection closes in the background.</summary>
    public void Dispose()
    {
        _isDisposed = true;
        ReleaseConnection();
    }

    private void ReleaseConnection()
    {
        if (Interlocked.Exchange(ref _connection, null) is { } connection)
        {
            _ = CloseAsync(connection);
        }
    }

    private void ShowNote(string? key)
    {
        NoteKey = key;
        noteChanged();
    }

    /// <summary>Live updates arrive on a background thread; the screen changes on the thread that opened it.</summary>
    private void OnScreen(Action change)
    {
        if (_uiContext is { } context)
        {
            context.Post(_ => change(), null);
        }
        else
        {
            change();
        }
    }

    private static async Task CloseAsync(IAsyncDisposable connection)
    {
        try
        {
            await connection.DisposeAsync();
        }
        catch (Exception failure)
        {
            Trace.TraceWarning("Closing the live updates failed: {0}", failure);
        }
    }
}
