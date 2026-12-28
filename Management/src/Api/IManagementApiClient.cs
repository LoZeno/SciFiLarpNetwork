using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api.HackingLog;
using SciFiLarpNetwork.Management.Api.HackingPlugs;
using SciFiLarpNetwork.Management.Api.Messages;
using SciFiLarpNetwork.Management.Api.WorkbenchProducts;

namespace SciFiLarpNetwork.Management.Api;

public interface IManagementApiClient
{
    Task<ManagementSession> SignInAsync(
        string apiBaseUrl,
        string userName,
        string password,
        string locale,
        CancellationToken cancellationToken = default);

    Task SignOutAsync(
        string apiBaseUrl,
        string locale,
        CancellationToken cancellationToken = default);

    Task<ManagementSession> RenewSessionAsync(
        string apiBaseUrl,
        string locale,
        CancellationToken cancellationToken = default);

    Task<ApiDiscovery> DiscoverAsync(
        string apiBaseUrl,
        string locale,
        CancellationToken cancellationToken = default);

    Task<SirenEntity> GetResourceAsync(
        string apiBaseUrl,
        string href,
        string locale,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads a PNG, JPEG, or WebP image from an advertised link within the configured API origin and path.
    /// </summary>
    Task<byte[]> GetImageAsync(
        string apiBaseUrl,
        string href,
        string locale,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads a file of <paramref name="mediaType"/>, such as a template, from an advertised link within the
    /// configured API origin and path.
    /// </summary>
    Task<byte[]> GetFileAsync(
        string apiBaseUrl,
        string href,
        string mediaType,
        string locale,
        CancellationToken cancellationToken = default);

    Task<SirenEntity> SubmitActionAsync(
        string apiBaseUrl,
        SirenAction action,
        JsonElement? body,
        string locale,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Submits an advertised JSON action whose successful response is a file of <paramref name="mediaType"/>, such as
    /// a PDF, and returns the file. Errors are read as Siren errors, as for <see cref="SubmitActionAsync"/>.
    /// </summary>
    Task<byte[]> DownloadActionAsync(
        string apiBaseUrl,
        SirenAction action,
        JsonElement body,
        string mediaType,
        string locale,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Submits an advertised <c>multipart/form-data</c> action with text <paramref name="fields"/> and one file, and
    /// returns the Siren answer. Errors are read as Siren errors, as for <see cref="SubmitActionAsync"/>.
    /// </summary>
    Task<SirenEntity> UploadFileActionAsync(
        string apiBaseUrl,
        SirenAction action,
        IReadOnlyDictionary<string, string> fields,
        UploadFile file,
        string locale,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This client cannot upload files.");

    /// <summary>Submits an advertised action that has no body and answers with no content, such as a removal.</summary>
    Task ExecuteActionAsync(
        string apiBaseUrl,
        SirenAction action,
        string locale,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This client cannot run actions without a result.");

    /// <summary>Submits an advertised action with a JSON body that answers with no content, such as a replacement.</summary>
    Task ExecuteActionAsync(
        string apiBaseUrl,
        SirenAction action,
        JsonElement body,
        string locale,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This client cannot run actions without a result.");

    /// <summary>
    /// Listens to the live message updates advertised at <paramref name="href"/>, within the configured API origin and
    /// path, with the signed-in session, and reports them to <paramref name="handlers"/>. Disposing the result closes
    /// the connection without reporting it as lost. Clients without live updates listen to nothing.
    /// </summary>
    Task<IAsyncDisposable> ListenForMessagesAsync(
        string apiBaseUrl,
        string href,
        MessageLiveHandlers handlers,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IAsyncDisposable>(NoListening.Instance);

    /// <summary>
    /// Listens to the live workbench product updates advertised at <paramref name="href"/>, as
    /// <see cref="ListenForMessagesAsync"/> does for messages.
    /// </summary>
    Task<IAsyncDisposable> ListenForWorkbenchProductsAsync(
        string apiBaseUrl,
        string href,
        WorkbenchProductLiveHandlers handlers,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IAsyncDisposable>(NoListening.Instance);

    /// <summary>
    /// Listens to the live hacking plug updates advertised at <paramref name="href"/>, as
    /// <see cref="ListenForMessagesAsync"/> does for messages.
    /// </summary>
    Task<IAsyncDisposable> ListenForHackingPlugsAsync(
        string apiBaseUrl,
        string href,
        HackingPlugLiveHandlers handlers,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IAsyncDisposable>(NoListening.Instance);

    /// <summary>
    /// Listens to the live hacking log updates advertised at <paramref name="href"/>, as
    /// <see cref="ListenForMessagesAsync"/> does for messages.
    /// </summary>
    Task<IAsyncDisposable> ListenForHackingLogAsync(
        string apiBaseUrl,
        string href,
        HackingLogLiveHandlers handlers,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IAsyncDisposable>(NoListening.Instance);

    private sealed class NoListening : IAsyncDisposable
    {
        public static readonly NoListening Instance = new();

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
