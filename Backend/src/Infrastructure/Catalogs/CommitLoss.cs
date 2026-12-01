namespace SciFiLarpNetwork.Backend.Infrastructure.Catalogs;

/// <summary>Why a stream version check rejected a commit; each catalog maps it to its own outcome.</summary>
internal enum CommitLoss
{
    /// <summary>Another command changed shared data first; the edited record itself had not moved on.</summary>
    ConcurrentChange,

    /// <summary>The edited record moved on from the version the edit started from.</summary>
    StaleVersion
}
