using SciFiLarpNetwork.Management.ViewModels.Media;

namespace SciFiLarpNetwork.Management.ViewModels.News;

/// <summary>Shows the news screen's dialogs. Each task completes when its dialog closes.</summary>
public interface INewsDialogService : IMediaDialogService
{
    Task ShowStoryEditorAsync(NewsEditorViewModel editor);
}
