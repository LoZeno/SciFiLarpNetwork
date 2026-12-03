namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

public sealed record DatapadFolderRemoved(Guid DatapadId, Guid FolderId, DateTimeOffset OccurredAtUtc);
