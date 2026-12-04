using SciFiLarpNetwork.Management.ViewModels.Media;

namespace SciFiLarpNetwork.Management.ViewModels.Messages;

/// <summary>Shows the message screen's dialogs. Each task completes when its dialog closes.</summary>
public interface IMessageDialogService : IMediaDialogService
{
    Task ShowMessageEditorAsync(MessageEditorViewModel editor);
}
